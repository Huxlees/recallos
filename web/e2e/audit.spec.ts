import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("alerts open the source reply and audit follows the case by correlation", async ({ page, playwright, baseURL }) => {
  const api = page.request;
  const { headers } = await staffSession(api);
  const { items: [patient] } = await (await api.get("/api/patients?q=SYN-001")).json();
  const title = "Synthetic audit " + randomUUID();
  const creation = await api.post("/api/cases", { headers, data: {
    patientId: patient.id, title, category: "Administrative", priority: "Standard",
    dueAt: new Date(Date.now() - 86_400_000).toISOString(),
  } });
  expect(creation.ok()).toBe(true);
  const { id: caseId } = await creation.json();
  const creationTrace = creation.headers()["x-request-id"];
  expect(creationTrace).toBeTruthy();
  const reason = "Synthetic auditable reply.";
  const response = await api.post("/api/replies", {
    headers, data: { caseId, patientExternalId: patient.externalId, body: reason, eventId: randomUUID() },
  });
  expect(response.ok()).toBe(true);
  const { reply } = await response.json();
  const notifications = await api.get("/api/notifications");
  expect(notifications.ok()).toBe(true);
  const alert = (await notifications.json()).find((item: { targetKey: string }) => item.targetKey === reply.id);
  expect(alert).toMatchObject({ caseId, kind: "Response review" });

  await page.goto(`/#/cases/${caseId}`);
  await page.getByRole("button", { name: "Operational alerts" }).click();
  const source = page.locator(`a[href="#/inbox?reply=${reply.id}"]`);
  await source.click();
  await expect(page.getByRole("heading", { name: "Response inbox" })).toBeVisible();
  const inbox = page.getByRole("main").getByRole("table");
  await expect(inbox.getByRole("row")).toHaveCount(2);
  await expect(inbox.getByText(reason, { exact: true })).toBeVisible();
  const acknowledged = await api.post(`/api/notifications/${alert.id}/acknowledge`, { headers });
  expect(acknowledged.status()).toBe(204);
  expect((await (await api.get("/api/notifications")).json()).some((item: { id: string }) => item.id === alert.id)).toBe(false);

  const reviewed = await api.post(`/api/replies/${reply.id}/review`, {
    headers, data: { intent: "Acknowledged", action: "Acknowledge", note: "Staff assessed the synthetic reply." },
  });
  expect(reviewed.ok()).toBe(true);
  const closed = await api.post(`/api/cases/${caseId}/outcomes`, {
    headers, data: { kind: "FollowUpCompleted", evidence: "Synthetic audit evidence", source: "Synthetic clinic record" },
  });
  expect(closed.ok()).toBe(true);

  await page.goto(`/#/cases/${caseId}`);
  await page.getByRole("link", { name: "Open audit trail" }).click();
  const audit = page.getByRole("main").getByRole("table");
  await expect(audit.getByRole("columnheader", { name: "Recorded (UTC)" })).toBeVisible();
  await expect(audit.getByText("Case created", { exact: true })).toBeVisible();
  await expect(audit.getByText("Reply reviewed", { exact: true })).toBeVisible();
  await expect(audit.getByText("Outcome verified", { exact: true })).toBeVisible();
  await page.getByRole("textbox", { name: "Correlation ID" }).fill(creationTrace);
  await page.getByRole("button", { name: "Filter audit" }).click();
  await expect(audit.getByRole("row")).toHaveCount(2);
  await expect(audit.getByRole("cell", { name: creationTrace, exact: true })).toBeVisible();

  const scope = new URLSearchParams({ caseId, correlation: creationTrace });
  const evidence = (await (await api.get("/api/audit?" + scope)).json()).items;
  expect(evidence).toMatchObject([{
    action: "Case created", actor: "Maya Rao", at: expect.any(Number), target: caseId, correlationId: creationTrace,
  }]);
  const mutate = await api.delete(`/api/audit/${evidence[0].id}`, { headers });
  expect([404, 405]).toContain(mutate.status());

  const analyst = await playwright.request.newContext({ baseURL });
  try {
    await staffSession(analyst, "analyst");
    expect((await analyst.get("/api/audit?" + scope)).status()).toBe(403);
    expect((await analyst.get("/api/notifications")).status()).toBe(403);
  } finally {
    await analyst.dispose();
  }
  const worker = await (await api.get("/api/recovery")).json();
  expect(worker).toMatchObject({ status: "disabled", lastSuccessfulCycleAt: null, failedCases: expect.any(Number) });
  expect(await (await api.get("/health/ready")).json()).toMatchObject({ status: "ready", database: true, worker: "disabled" });
});

test("clinic settings validate and expose a browser-compatible timezone", async ({ page, playwright, baseURL }) => {
  const api = page.request;
  const { headers } = await staffSession(api);
  const original = await (await api.get("/api/settings")).json();
  const invalid = await api.put("/api/settings", { headers, data: { ...original, timeZone: "Unrecognized/Zone" } });
  expect(invalid.status()).toBe(400);
  const coordinator = await playwright.request.newContext({ baseURL });
  try {
    const { headers: limited } = await staffSession(coordinator, "coordinator");
    expect((await coordinator.put("/api/settings", { headers: limited, data: original })).status()).toBe(403);
  } finally {
    await coordinator.dispose();
  }
  try {
    await page.goto("/#/settings");
    await page.getByRole("textbox", { name: "Timezone" }).fill("Pacific Standard Time");
    await page.getByRole("button", { name: "Save clinic settings" }).click();
    await expect(page.getByText("Clinic settings saved.")).toBeVisible();
    expect(await (await api.get("/api/session")).json()).toMatchObject({ timeZone: "America/Los_Angeles" });
    await page.goto("/#/integrations");
    await expect(page.getByRole("heading", { name: "Integration center" })).toBeVisible();
    await expect(page.getByRole("table").getByText("Scheduling and calendar")).toBeVisible();
    const records = await api.get("/api/audit");
    expect((await records.json()).items).toEqual(expect.arrayContaining([
      expect.objectContaining({ action: "Clinic settings updated", actor: "Maya Rao" }),
    ]));
  } finally {
    expect((await api.put("/api/settings", { headers, data: original })).ok()).toBe(true);
  }
});
