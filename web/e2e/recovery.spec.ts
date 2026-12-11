import { expect, test, type APIRequestContext } from "@playwright/test";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { isoLocal } from "../src/api";

const admin = "admin@recallos.test";
const password = "RecallDemo2026!";

async function signIn(request: APIRequestContext, email: string) {
  const guest = await request.get("/api/auth/csrf");
  const { token } = await guest.json();
  expect((await request.post("/api/auth/login", { headers: { "X-Recall-CSRF": token }, data: { email, password } })).ok()).toBe(true);
  const profile = await request.get("/api/session");
  expect(profile.ok()).toBe(true);
  return { "X-Recall-CSRF": (await profile.json()).csrf as string };
}

test("staff can verify a case after simulated outreach and a reply", async ({ page }) => {
  await page.goto("/");
  await page.getByRole("button", { name: "Use synthetic demo" }).click();
  await expect(page.getByRole("heading", { name: "Command center" })).toBeVisible();
  await page.getByRole("link", { name: "Patients", exact: true }).click();
  await page.getByRole("button", { name: "New patient" }).click();
  const externalId = `E2E-${Date.now()}`;
  await page.getByLabel("Patient name").fill("Browser Sample Patient");
  await page.getByLabel("External ID").fill(externalId);
  await page.getByLabel("Phone").fill("+12025550100");
  await page.getByLabel("Contact consent granted").check();
  await page.getByRole("button", { name: "Create patient" }).click();
  await expect(page.getByRole("heading", { name: "Browser Sample Patient" })).toBeVisible();
  await page.getByRole("link", { name: "New follow-up" }).click();
  await page.getByLabel("Follow-up title").fill("Browser recovery case");
  await page.getByLabel("Due time (your local timezone)").fill(isoLocal(Date.now() - 72_000_000));
  await page.getByRole("button", { name: "Create follow-up" }).click();
  await expect(page.getByRole("heading", { name: "Browser recovery case" })).toBeVisible();
  const caseUrl = page.url();
  await page.getByRole("button", { name: "Request contact" }).click();
  await page.getByLabel("Reason").fill("Run synthetic end-to-end case.");
  await page.getByRole("dialog").getByRole("button", { name: "Request contact" }).click();
  await page.getByRole("button", { name: "Approve contact" }).click();
  await page.getByRole("button", { name: "Record simulated attempt" }).click();
  await expect(page.getByText("Simulated Delivered")).toBeVisible();
  await expect(page.getByRole("heading", { name: "Verified outcome" })).toHaveCount(0);
  await page.getByRole("link", { name: "Open inbox" }).click();
  await page.getByRole("button", { name: "Simulate reply" }).click();
  await page.getByRole("textbox", { name: "Patient reply", exact: true }).fill("Please call me back.");
  await page.getByRole("button", { name: "Record simulated reply" }).click();
  const reply = page.getByRole("row").filter({ hasText: "Please call me back." });
  await reply.getByRole("button", { name: "Review", exact: true }).click();
  await page.getByLabel("Review note").fill("Confirmed the patient wants a callback.");
  await page.getByRole("button", { name: "Record review" }).click();
  await expect(reply.getByText("Reviewed")).toBeVisible();
  await page.goto(caseUrl);
  await page.getByRole("button", { name: "Schedule", exact: true }).click();
  await page.getByLabel("Staff member").selectOption({ label: "Maya Rao" });
  await page.getByLabel("Booking type").selectOption("Callback");
  await page.getByRole("button", { name: "Book appointment" }).click();
  await expect(page.getByText("Scheduled", { exact: true }).first()).toBeVisible();
  await page.getByRole("button", { name: "Verify outcome", exact: true }).click();
  await page.getByRole("combobox", { name: "Outcome", exact: true }).selectOption("AppointmentScheduled");
  await page.getByLabel("Evidence reference").fill("Synthetic scheduler record");
  await page.getByLabel("Verification source").fill("Local clinic calendar");
  await page.getByRole("button", { name: "Verify and close" }).click();
  await expect(page.getByRole("heading", { name: "Verified outcome" })).toBeVisible();
  await expect(page.getByText("Synthetic scheduler record", { exact: false })).toBeVisible();
});

test("API scopes patients by clinic and enforces staff permissions", async ({ playwright, baseURL }) => {
  const aster = await playwright.request.newContext({ baseURL });
  const juniper = await playwright.request.newContext({ baseURL });
  const analyst = await playwright.request.newContext({ baseURL });
  const frontDesk = await playwright.request.newContext({ baseURL });
  try {
    await signIn(aster, admin);
    await signIn(juniper, "juniper@recallos.test");
    const analystHeaders = await signIn(analyst, "analyst@recallos.test");
    await signIn(frontDesk, "frontdesk@recallos.test");
    const patients = await aster.get("/api/patients?q=SYN-001");
    expect(patients.ok()).toBe(true);
    const { items } = await patients.json();
    expect((await juniper.get(`/api/patients/${items[0].id}`)).status()).toBe(404);
    expect((await analyst.get("/api/patients")).status()).toBe(403);
    expect((await analyst.post("/api/recovery/run", { headers: analystHeaders })).status()).toBe(403);
    expect((await aster.post("/api/recovery/run")).status()).toBe(400);
    expect((await frontDesk.get(`/api/patients/${items[0].id}`)).status()).toBe(403);
    expect((await frontDesk.get("/api/tasks")).status()).toBe(403);
    const [{ id }] = (await (await aster.get("/api/cases")).json()).items;
    const bookingContext = await frontDesk.get(`/api/cases/${id}`);
    expect(bookingContext.ok()).toBe(true);
    const scoped = await bookingContext.json();
    expect(scoped.followUp.patient.name).toBeTruthy();
    expect(scoped.followUp.patient.email).toBeUndefined();
    expect(scoped.replies).toEqual([]);
    expect(scoped.notes).toEqual([]);
    expect(scoped.audit).toEqual([]);
  } finally { await Promise.all([aster.dispose(), juniper.dispose(), analyst.dispose(), frontDesk.dispose()]); }
});

test("signing out revokes the staff member's existing sessions", async ({ playwright, baseURL }) => {
  const first = await playwright.request.newContext({ baseURL });
  const second = await playwright.request.newContext({ baseURL });
  try {
    const headers = await signIn(first, "coordinator@recallos.test");
    await signIn(second, "coordinator@recallos.test");
    expect((await first.post("/api/auth/logout", { headers })).status()).toBe(204);
    expect((await second.get("/api/session")).status()).toBe(401);
  } finally { await Promise.all([first.dispose(), second.dispose()]); }
});

test("simulated inbound events are replay-safe and uncertain patient matches go to review", async ({ request }) => {
  const headers = await signIn(request, admin);
  const items = (await (await request.get("/api/cases?q=SYN-001")).json()).items;
  const data = { caseId: items[0].id, patientExternalId: "WRONG-PATIENT", eventId: crypto.randomUUID(), body: "Maybe" };
  const first = await request.post("/api/replies", { headers, data });
  expect(first.ok()).toBe(true);
  const reply = await first.json();
  expect(reply.reply.caseId).toBeNull();
  expect(reply.reply.intent).toBe("Ambiguous");
  const retry = await request.post("/api/replies", { headers, data });
  expect(retry.ok()).toBe(true);
  expect(await retry.json()).toMatchObject({ replayed: true, reply: { id: reply.reply.id } });
  const matched = await request.post(`/api/replies/${reply.reply.id}/match`, {
    headers, data: { caseId: items[0].id, patientExternalId: "SYN-001", reason: "Matched using the synthetic external ID." },
  });
  expect(matched.ok()).toBe(true);
  expect(await matched.json()).toMatchObject({ caseId: items[0].id });
  const replayAfterMatch = await request.post("/api/replies", { headers, data });
  expect(replayAfterMatch.ok()).toBe(true);
  expect(await replayAfterMatch.json()).toMatchObject({ replayed: true, reply: { id: reply.reply.id } });
});

test("OpenAPI, evaluation and CSV use the active clinic and seeded fixtures", async ({ request }) => {
  const headers = await signIn(request, admin);
  const contract = await request.get("/openapi/v1.json");
  expect(contract.ok()).toBe(true);
  expect((await contract.json()).paths["/api/cases"]).toBeDefined();
  const evaluation = await request.get("/api/evaluation");
  expect(evaluation.ok()).toBe(true);
  const result = await evaluation.json();
  expect(result.total).toBe(100);
  expect(result.confusion).toHaveLength(10);
  const evidence = process.env.RECALLOS_CAPTURE_DIR;
  if (evidence) {
    await mkdir(evidence, { recursive: true });
    await writeFile(join(evidence, "classifier-results.json"), JSON.stringify(result, null, 2) + "\n");
  }

  const key = `CSV-${Date.now()}`;
  const csv = `ExternalId,Name,Email,Phone,PreferredChannel,Consent\n${key},=2+2,example@example.test,+12025550100,Sms,true`;
  const preview = await request.post("/api/imports/patients", { headers, data: { csv, commit: false } });
  expect(await preview.json()).toMatchObject({ valid: 1, imported: 0, errors: [] });
  expect((await (await request.get(`/api/patients?q=${key}`)).json()).total).toBe(0);
  const commit = await request.post("/api/imports/patients", { headers, data: { csv, commit: true } });
  expect(await commit.json()).toMatchObject({ valid: 1, imported: 1, errors: [] });
  const duplicate = await request.post("/api/imports/patients", { headers, data: { csv, commit: true } });
  expect(await duplicate.json()).toMatchObject({ valid: 0, imported: 0, errors: [{ row: 2, error: "Duplicate import key." }] });
  expect(await (await request.get("/api/exports/patients")).text()).toContain(`"${key}","'=2+2"`);
});

test("mobile navigation exposes the staff work queue without page overflow", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/");
  await page.getByRole("button", { name: "Use synthetic demo" }).click();
  await expect(page.getByRole("heading", { name: "Command center" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Recovery activity" })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
  await page.getByRole("button", { name: "Open navigation" }).click();
  await page.getByRole("navigation").getByRole("link", { name: "Follow-up queue" }).click();
  await expect(page.getByRole("heading", { name: "Follow-up work queue" })).toBeVisible();
});

test("recovery alerts can be acknowledged and the demo reset creates 100 active cases", async ({ request }) => {
  const headers = await signIn(request, admin);
  const reset = await request.post("/api/evaluation/reset", { headers, data: { reason: "RESET DEMO" } });
  expect(reset.ok()).toBe(true);
  expect(await reset.json()).toMatchObject({ scenarios: 100 });
  const dashboard = await request.get("/api/dashboard");
  expect((await dashboard.json()).report.active).toBe(100);
  const execute = await request.post("/api/recovery/run", { headers });
  expect(execute.ok()).toBe(true);
  expect((await execute.json()).processed).toBeGreaterThan(0);
  const alerts = await request.get("/api/notifications");
  expect(alerts.ok()).toBe(true);
  const entries = await alerts.json();
  const overdue = entries.find((item: { kind: string }) => item.kind === "Overdue");
  expect(overdue).toBeDefined();
  const read = await request.post(`/api/notifications/${overdue.id}/acknowledge`, { headers });
  expect(read.status()).toBe(204);
  const visible = await (await request.get("/api/notifications")).json();
  expect(visible.some((item: { id: string }) => item.id === overdue.id)).toBe(false);
});
