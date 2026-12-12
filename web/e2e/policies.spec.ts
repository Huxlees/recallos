import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("staff preview and activate a validated policy while existing cases keep their version", async ({ page }) => {
  const { headers } = await staffSession(page.request);
  const api = page.request;
  const policyBefore = await api.get("/api/policies");
  expect(policyBefore.ok()).toBe(true);
  const versionsBefore = await policyBefore.json();
  const previous = versionsBefore.find((item: { active: boolean }) => item.active);
  const patients = await api.get("/api/patients?q=SYN-001");
  expect(patients.ok()).toBe(true);
  const { items: [patient] } = await patients.json();
  const dueAt = new Date(Date.now() - 86_400_000).toISOString();
  const form = { patientId: patient.id, title: "Synthetic policy retention", category: "Administrative", priority: "Standard", dueAt };
  const create = async (title: string) => {
    const result = await api.post("/api/cases", { headers, data: { ...form, title } });
    expect(result.ok()).toBe(true);
    return (await result.json()).id as string;
  };
  const existing = await create(form.title);
  const caseBeforePreview = await (await api.get(`/api/cases/${existing}`)).json();
  const draft = { name: "Synthetic recovery policy " + randomUUID(), leadMinutes: 0, retryMinutes: 1,
    maxAttempts: 1, requireApproval: false, escalateOnFailure: false };
  const invalid = await api.post("/api/policies/preview", { headers, data: { ...draft, retryMinutes: 0 } });
  expect(invalid.status()).toBe(400);

  await page.goto("/#/policies");
  await page.getByRole("button", { name: "New policy version" }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByRole("textbox", { name: "Policy name" }).fill(draft.name);
  await dialog.getByRole("spinbutton", { name: "Retry interval (minutes)" }).fill("1");
  await dialog.getByRole("spinbutton", { name: "Maximum attempts" }).fill("1");
  await dialog.getByRole("checkbox", { name: "Require staff approval" }).uncheck();
  await dialog.getByRole("checkbox", { name: "Escalate failed final attempts" }).uncheck();
  const preview = dialog.getByRole("button", { name: "Preview policy" });
  const activation = dialog.getByRole("button", { name: "Activate previewed policy" });
  await preview.click();
  await expect(activation).toBeVisible();
  await expect(dialog.getByText(/record a simulated attempt/i)).toBeVisible();
  expect(await (await api.get("/api/policies")).json()).toEqual(versionsBefore);
  expect(await (await api.get(`/api/cases/${existing}`)).json()).toEqual(caseBeforePreview);

  await dialog.getByRole("spinbutton", { name: "Lead time (minutes)" }).fill("15");
  await expect(activation).toHaveCount(0);
  await preview.click();
  await activation.click();
  await expect(page.getByRole("row").filter({ hasText: draft.name }).getByText("Active", { exact: true })).toBeVisible();
  const versions = await (await api.get("/api/policies")).json();
  const activated = versions.find((item: { active: boolean }) => item.active);
  expect(activated).toMatchObject({ ...draft, leadMinutes: 15, version: previous.version + 1 });
  expect(versions.find((item: { id: string }) => item.id === previous.id)).toMatchObject({ active: false });

  const oldCase = await (await api.get(`/api/cases/${existing}`)).json();
  expect(oldCase.followUp.policy.id).toBe(previous.id);
  const edited = await api.put(`/api/cases/${existing}`, { headers, data: { ...form, version: oldCase.followUp.version } });
  expect(edited.ok()).toBe(true);
  expect((await (await api.get(`/api/cases/${existing}`)).json()).followUp.policy.id).toBe(previous.id);
  await page.goto(`/#/cases/${existing}`);
  await expect(page.getByText(previous.name + " · v" + previous.version)).toBeVisible();

  const next = await create("Synthetic policy applied");
  const activeCase = await (await api.get(`/api/cases/${next}`)).json();
  expect(activeCase.followUp.policy.id).toBe(activated.id);
  expect((await api.post(`/api/cases/${next}/actions/review-contact`, {
    headers, data: { reason: "Synthetic policy failure verification." },
  })).ok()).toBe(true);
  expect((await api.post(`/api/cases/${next}/contact`, { headers, data: {
    operationKey: randomUUID(), channel: patient.preferredChannel, simulateFailure: true,
  } })).ok()).toBe(true);
  const failed = await (await api.get(`/api/cases/${next}`)).json();
  expect(failed.followUp).toMatchObject({ state: "NeedsReview", nextActionAt: null });
  expect(failed.tasks).toMatchObject([{ title: "Review failed contact", escalated: false }]);
  expect(failed.outcome).toBeNull();
});
