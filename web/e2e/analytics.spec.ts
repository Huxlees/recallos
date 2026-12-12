import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("analytics and CSV reconcile separate stages in one overdue cohort", async ({ page, playwright, baseURL }) => {
  const api = page.request;
  const { headers } = await staffSession(api);
  const before = await api.get("/api/dashboard");
  expect(before.ok()).toBe(true);
  const initialDashboard = (await before.json()).report;
  const key = randomUUID();
  const ownerName = "Synthetic Report " + key;
  const createdOwner = await api.post("/api/staff", { headers, data: {
    displayName: ownerName, email: key + "@recallos.test", role: "Patient Coordinator", password: "RecallReport2026!",
  } });
  expect(createdOwner.ok()).toBe(true);
  const { id: staffId } = await createdOwner.json();
  const patients = await api.get("/api/patients?q=SYN-001");
  expect(patients.ok()).toBe(true);
  const { items: [patient] } = await patients.json();
  const dueAt = new Date(Date.now() - 86_400_000).toISOString();
  const cases = [];
  for (const title of ["Delivered reminder", "Acknowledged reply", "Booked callback", "Verified follow-up"]) {
    const result = await api.post("/api/cases", { headers, data: {
      patientId: patient.id, title, dueAt, category: "Callback", priority: "Standard", assigneeId: staffId,
    } });
    expect(result.ok()).toBe(true);
    cases.push((await result.json()).id);
  }
  const [contact, acknowledgement, booking, verified] = cases;
  const post = async (route: string, data: object) => {
    const response = await api.post(route, { headers, data });
    expect(response.ok(), route).toBe(true);
    return response.json();
  };
  const reportPath = "/api/analytics?" + new URLSearchParams({ category: "Callback", staff: staffId });
  const readReport = async () => {
    const response = await api.get(reportPath);
    expect(response.ok()).toBe(true);
    return response.json();
  };
  const prepare = () => post(`/api/cases/${contact}/actions/review-contact`, { reason: "Synthetic report contact." });
  await prepare();
  await post(`/api/cases/${contact}/contact`, { operationKey: randomUUID(), channel: patient.preferredChannel, simulateFailure: true });
  const afterFailedAttempt = await readReport();
  expect(afterFailedAttempt.funnel).toEqual(expect.arrayContaining([
    { label: "Contact attempts", count: 1 }, { label: "Simulated deliveries", count: 0 }, { label: "Contacted cases without reply", count: 0 },
  ]));
  await prepare();
  await post(`/api/cases/${contact}/contact`, { operationKey: randomUUID(), channel: patient.preferredChannel, simulateFailure: false });
  const { reply } = await post("/api/replies", {
    caseId: acknowledgement, patientExternalId: patient.externalId, eventId: randomUUID(), body: "Yes, I confirm.",
  });
  await post(`/api/replies/${reply.id}/review`, { intent: "Acknowledged", action: "Acknowledge", note: "Synthetic acknowledgement." });
  const startsAt = Date.now() + 86_400_000;
  await post(`/api/cases/${booking}/schedule`, {
    staffId, kind: "Callback", startsAt: new Date(startsAt).toISOString(), endsAt: new Date(startsAt + 1_800_000).toISOString(),
  });
  expect(await readReport()).toMatchObject({ total: 4, verified: 0, overdueCohort: 4, recoveredOverdue: 0, recoveryRate: 0 });
  await post(`/api/cases/${verified}/outcomes`, {
    kind: "FollowUpCompleted", evidence: "Synthetic report evidence", source: "Synthetic clinic record",
  });
  const report = await readReport();
  expect(report).toMatchObject({ total: 4, active: 3, overdue: 3, verified: 1, overdueCohort: 4, recoveredOverdue: 1, recoveryRate: 25,
    workload: [{ label: ownerName, count: 3 }], outcomes: [{ label: "FollowUpCompleted", count: 1 }] });
  expect(report.funnel).toEqual(expect.arrayContaining([
    { label: "Contact attempts", count: 2 }, { label: "Simulated deliveries", count: 1 }, { label: "Replies received", count: 1 },
    { label: "Contacted cases without reply", count: 1 }, { label: "Callbacks booked", count: 1 }, { label: "Verified completions", count: 1 },
  ]));
  expect(report.trend.reduce((total: number, day: { attempts: number }) => total + day.attempts, 0)).toBe(2);
  expect(report.trend.reduce((total: number, day: { verified: number }) => total + day.verified, 0)).toBe(1);

  const outside = await api.get(reportPath + "&from=" + encodeURIComponent(new Date(Date.now() + 86_400_000).toISOString()));
  expect(outside.ok()).toBe(true);
  expect(await outside.json()).toMatchObject({ total: 0, overdueCohort: 0, recoveredOverdue: 0, recoveryRate: 0 });

  const secondary = await playwright.request.newContext({ baseURL });
  try {
    await staffSession(secondary, "juniper");
    const other = await secondary.get(reportPath);
    expect(other.ok()).toBe(true);
    expect(await other.json()).toMatchObject({ total: 0, overdueCohort: 0, recoveredOverdue: 0, recoveryRate: 0 });
  } finally {
    await secondary.dispose();
  }

  await page.goto("/#/analytics");
  await page.getByRole("combobox", { name: "Owner" }).selectOption(staffId);
  await page.getByRole("combobox", { name: "Category" }).selectOption("Callback");
  await page.getByRole("button", { name: "Apply filters" }).click();
  await expect(page.getByText("1 of 4 overdue cases recovered (25%)")).toBeVisible();
  const exportLink = page.getByRole("link", { name: "Export report" });
  const csvResponse = await api.get((await exportLink.getAttribute("href"))!);
  expect(csvResponse.ok()).toBe(true);
  const csvLines = (await csvResponse.text()).trimEnd().split(/\r?\n/);
  expect(csvLines).toEqual(expect.arrayContaining([
    '"Overdue cohort","4","Summary"', '"Recovered overdue","1","Summary"', '"Recovery rate (%)","25","Summary"',
    '"Contact attempts","2","Funnel"', '"FollowUpCompleted","1","Outcomes"', `"${ownerName}","3","Workload"`,
  ]));

  const dashboard = await api.get("/api/dashboard");
  expect(dashboard.ok()).toBe(true);
  expect((await dashboard.json()).report).toMatchObject({
    active: initialDashboard.active + 3, overdue: initialDashboard.overdue + 3, verified: initialDashboard.verified + 1,
  });
  await page.goto("/#/");
  const dueSoon = page.getByRole("link", { name: /^Due in the next 24 hours/ });
  await expect(dueSoon).toHaveAttribute("href", "#/cases?dueSoon=true");
  await dueSoon.click();
  await expect(page.getByRole("checkbox", { name: "Due in 24 hours" })).toBeChecked();
});
