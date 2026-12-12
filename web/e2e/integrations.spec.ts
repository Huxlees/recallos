import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("the integration center validates batches and shows scoped adapter activity", async ({ page, playwright, baseURL }) => {
  const api = page.request;
  const { headers } = await staffSession(api);
  const { items: [patient] } = await (await api.get("/api/patients?q=SYN-001")).json();
  const reference = randomUUID();
  const title = "Synthetic integration " + reference;
  const dueAt = new Date(Date.now() + 86_400_000).toISOString();
  const csv = `ImportId,PatientExternalId,Title,Category,Priority,DueAt\n${reference},${patient.externalId},${title},Callback,Standard,${dueAt}`;
  const invalid = csv + `\n${randomUUID()},SYN-NO-MATCH,Invalid row,Callback,Standard,${dueAt}`;

  await page.goto("/#/integrations");
  await expect(page.getByRole("row").filter({ hasText: "SMS and email" }).getByText("Available", { exact: true })).toBeVisible();
  await page.getByRole("combobox", { name: "Record type" }).selectOption("cases");
  const contents = page.getByRole("textbox", { name: "CSV content" });
  const validate = page.getByRole("button", { name: "Validate CSV" });
  const commit = page.getByRole("button", { name: "Import validated rows" });
  await contents.fill(invalid);
  await validate.click();
  await expect(page.getByRole("status").filter({ hasText: /1 of 2 valid.*0 imported/ })).toBeVisible();
  await expect(page.getByText("Patient external ID was not found in the clinic.")).toBeVisible();
  await expect(commit).toHaveCount(0);

  await contents.fill(csv);
  await validate.click();
  await expect(commit).toBeVisible();
  await contents.fill(csv + "\n");
  await expect(commit).toHaveCount(0);
  await validate.click();
  await commit.click();
  await expect(page.getByRole("status").filter({ hasText: /1 of 1 valid.*1 imported/ })).toBeVisible();
  await expect(page.getByRole("row").filter({ hasText: "Clinic data" }).getByText("Import committed")).toBeVisible();
  const result = await api.get("/api/cases?q=" + encodeURIComponent(title));
  expect(result.ok()).toBe(true);
  const { items: [followUp] } = await result.json();
  expect(followUp.title).toBe(title);
  const duplicate = await api.post("/api/imports/cases", { headers, data: { csv, commit: true } });
  expect(await duplicate.json()).toMatchObject({ imported: 0, errors: [{ row: 2, error: "Duplicate import key." }] });

  const inbound = { eventId: randomUUID(), caseId: followUp.id, patientExternalId: patient.externalId, body: "Please call me back." };
  expect((await api.post("/api/replies", { data: inbound })).status()).toBe(400);
  expect((await api.post("/api/replies", { headers, data: { ...inbound, eventId: "" } })).status()).toBe(400);
  const recorded = await api.post("/api/replies", { headers, data: inbound });
  expect(recorded.ok()).toBe(true);
  const { reply } = await recorded.json();
  expect(reply.caseId).toBe(followUp.id);
  expect(await (await api.post("/api/replies", { headers, data: inbound })).json()).toMatchObject({ replayed: true, reply: { id: reply.id } });
  expect((await api.post("/api/replies", { headers, data: { ...inbound, body: "Different synthetic response." } })).status()).toBe(409);
  await page.reload();
  await expect(page.getByRole("row").filter({ hasText: "Inbound responses" }).getByText("Reply received")).toBeVisible();

  const alternate = await playwright.request.newContext({ baseURL });
  try {
    expect((await alternate.post("/api/replies", { data: inbound })).status()).toBe(401);
    const { headers: analystHeaders } = await staffSession(alternate, "analyst");
    expect((await alternate.post("/api/replies", { headers: analystHeaders, data: inbound })).status()).toBe(403);
    expect((await alternate.get("/api/exports/cases")).status()).toBe(403);
  } finally {
    await alternate.dispose();
  }
  const otherClinic = await playwright.request.newContext({ baseURL });
  try {
    const { headers: otherHeaders } = await staffSession(otherClinic, "juniper");
    const unrelated = await otherClinic.post("/api/replies", { headers: otherHeaders, data: inbound });
    expect(unrelated.ok()).toBe(true);
    expect(await unrelated.json()).toMatchObject({ replayed: false, reply: { caseId: null } });
  } finally {
    await otherClinic.dispose();
  }

  const settings = await (await api.get("/api/settings")).json();
  try {
    expect((await api.put("/api/settings", { headers, data: { ...settings, outreachEnabled: false } })).ok()).toBe(true);
    await page.reload();
    await expect(page.getByRole("row").filter({ hasText: "SMS and email" }).getByText("Paused", { exact: true })).toBeVisible();
  } finally {
    expect((await api.put("/api/settings", { headers, data: settings })).ok()).toBe(true);
  }
});
