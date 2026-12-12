import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("approved previews match simulated SMS, email, and manual contact records", async ({ request }) => {
  const { headers } = await staffSession(request);
  for (const [channel, delivery] of [
    ["Sms", "SimulatedDelivered"], ["Email", "SimulatedFailed"], ["Manual", "ManualRecorded"],
  ]) {
    await test.step(channel, async () => {
      const patient = { name: `Synthetic ${channel} Contact`, externalId: `R09-${randomUUID()}`, email: "patient@example.test",
        phone: "+12025550100", preferredChannel: channel, consent: true };
      const created = await request.post("/api/patients", { headers, data: patient });
      expect(created.ok()).toBe(true);
      const { id: patientId } = await created.json();
      const followUp = await request.post("/api/cases", {
        headers, data: { patientId, title: `Synthetic ${channel} follow-up`, category: "Consultation", priority: "Standard",
          dueAt: new Date(Date.now() + 86_400_000).toISOString() },
      });
      expect(followUp.ok()).toBe(true);
      const { id } = await followUp.json();
      expect((await request.post(`/api/cases/${id}/actions/review-contact`, {
        headers, data: { reason: "Synthetic communications fixture." },
      })).ok()).toBe(true);
      const response = await request.get(`/api/cases/${id}/contact-preview`);
      expect(response.ok()).toBe(true);
      const preview = await response.json();
      expect(preview.body).toContain(patient.name);

      const operation = { operationKey: randomUUID(), channel, simulateFailure: channel === "Email", previewDigest: preview.digest };
      const send = () => request.post(`/api/cases/${id}/contact`, { headers, data: operation });
      const attempt = await send();
      expect(attempt.ok()).toBe(true);
      const receipt = await attempt.json();
      expect(receipt).toMatchObject({ body: preview.body, channel, delivery });
      expect(await (await send()).json()).toMatchObject({ id: receipt.id });
      expect((await request.post(`/api/cases/${id}/contact`, {
        headers, data: { ...operation, simulateFailure: !operation.simulateFailure },
      })).status()).toBe(409);
      const detail = await (await request.get(`/api/cases/${id}`)).json();
      expect(detail.attempts).toHaveLength(1);
      expect(detail.audit).toEqual(expect.arrayContaining([expect.objectContaining({ action: "Contact attempt recorded" })]));
      expect(detail.outcome).toBeNull();
    });
  }
});

test("approval rejects a changed draft and rechecks consent at dispatch", async ({ request }) => {
  const { headers } = await staffSession(request);
  const patient = { externalId: `R10-${randomUUID()}`, name: "Synthetic Preview Patient", preferredChannel: "Sms", consent: true,
    email: "patient@example.test", phone: "+12025550100" };
  const savedPatient = await request.post("/api/patients", { headers, data: patient });
  expect(savedPatient.ok()).toBe(true);
  const { id: patientId } = await savedPatient.json();
  const followUp = await request.post("/api/cases", { headers, data: { patientId, title: "Synthetic approval check",
    category: "Consultation", priority: "Standard", dueAt: new Date(Date.now() + 86_400_000).toISOString() } });
  expect(followUp.ok()).toBe(true);
  const { id } = await followUp.json();
  expect((await request.post(`/api/cases/${id}/actions/review-contact`, {
    headers, data: { reason: "Synthetic approval check." },
  })).ok()).toBe(true);

  const templates = await (await request.get("/api/templates")).json();
  const template = templates.find((item: { channel: string }) => item.channel === "Sms");
  const edit = (name: string, body: string) => request.put(`/api/templates/${template.id}`, { headers, data: { name, body } });
  expect((await edit(template.name, "Hello {{patient")).status()).toBe(400);
  expect((await edit(template.name, "Hello {{unknown}}.")).status()).toBe(400);

  const preview = await (await request.get(`/api/cases/${id}/contact-preview`)).json();
  try {
    expect((await edit(template.name, "Updated synthetic reminder for {{patient}}.")).ok()).toBe(true);
    expect((await request.post(`/api/cases/${id}/contact`, { headers, data: {
      operationKey: randomUUID(), channel: "Sms", simulateFailure: false, previewDigest: preview.digest,
    } })).status()).toBe(409);
    const newPreview = await (await request.get(`/api/cases/${id}/contact-preview`)).json();
    expect(newPreview.digest).not.toBe(preview.digest);
    expect((await request.put(`/api/patients/${patientId}`, { headers, data: { ...patient, consent: false } })).ok()).toBe(true);
    expect((await request.post(`/api/cases/${id}/contact`, { headers, data: {
      operationKey: randomUUID(), channel: "Sms", simulateFailure: false, previewDigest: newPreview.digest,
    } })).status()).toBe(409);
    expect((await (await request.get(`/api/cases/${id}`)).json()).attempts).toHaveLength(0);
  } finally {
    expect((await edit(template.name, template.body)).ok()).toBe(true);
  }
});

test("staff preview and save a validated template from the communication center", async ({ page }) => {
  const { headers } = await staffSession(page.request);
  const list = await page.request.get("/api/templates");
  expect(list.ok()).toBe(true);
  const original = (await list.json()).find((item: { channel: string }) => item.channel === "Sms");
  const body = "Synthetic template editor for {{patient}}.";
  try {
    await page.goto("/#/communications");
    const row = page.getByRole("row").filter({ hasText: original.name });
    await row.getByRole("button", { name: "Edit template" }).click();
    const modal = page.getByRole("dialog");
    await modal.getByRole("textbox", { name: "Template body" }).fill(body);
    await modal.getByRole("button", { name: "Preview message" }).click();
    await expect(modal.getByText("Synthetic template editor for Sample patient.")).toBeVisible();
    await modal.getByRole("button", { name: "Save template" }).click();
    await expect(modal).toHaveCount(0);
    const updated = (await (await page.request.get("/api/templates")).json()).find((item: { id: string }) => item.id === original.id);
    expect(updated).toMatchObject({ body });
  } finally {
    const restore = await page.request.put(`/api/templates/${original.id}`, { headers, data: { name: original.name, body: original.body } });
    expect(restore.ok()).toBe(true);
  }
});
