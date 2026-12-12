import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("the escalation board persists assignment and resolution without creating duplicate work", async ({ request, page }) => {
  const { headers, id: assigneeId } = await staffSession(request);
  const patients = await request.get("/api/patients?q=SYN-001");
  expect(patients.ok()).toBe(true);
  const { items: [patient] } = await patients.json();
  const created = await request.post("/api/cases", {
    headers,
    data: { patientId: patient.id, title: "Synthetic escalation board case", category: "Referral", priority: "Standard",
      dueAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(), assigneeId },
  });
  expect(created.ok()).toBe(true);
  const { id } = await created.json();
  const reason = `Synthetic escalation ${randomUUID()}`;
  for (let operation = 0; operation < 2; operation++) {
    const escalation = await request.post(`/api/cases/${id}/actions/escalate`, { headers, data: { reason } });
    expect(escalation.ok()).toBe(true);
  }
  const inbound = await request.post("/api/replies", {
    headers, data: { caseId: id, patientExternalId: patient.externalId, eventId: randomUUID(), body: "Maybe." },
  });
  expect(inbound.ok()).toBe(true);
  const { reply } = await inbound.json();
  const rerouted = await request.post(`/api/replies/${reply.id}/review`, {
    headers, data: { intent: "Ambiguous", action: "Escalate", note: "Synthetic follow-up also needs escalation." },
  });
  expect(rerouted.ok()).toBe(true);
  const details = await request.get(`/api/cases/${id}`);
  expect(details.ok()).toBe(true);
  const { tasks } = await details.json();
  expect(tasks).toHaveLength(1);
  expect(tasks[0]).toMatchObject({ assigneeId, escalated: true, priority: "High", resolvedAt: null });
  expect(tasks[0].dueAt).toBeGreaterThan(tasks[0].createdAt);

  await page.goto("/");
  await page.getByRole("button", { name: "Use synthetic demo" }).click();
  await page.getByRole("link", { name: "Escalations", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Escalation center" })).toBeVisible();
  const row = page.getByRole("row").filter({ hasText: reason });
  await expect(row).toHaveCount(1);
  await page.getByLabel("Overdue only").check();
  await expect(row).toHaveCount(0);
  await page.getByLabel("Overdue only").uncheck();

  await row.getByRole("button", { name: "Manage" }).click();
  await page.getByLabel("Staff member").selectOption({ label: "Jordan Ellis" });
  const note = "Synthetic reviewer will check the referral record.";
  await page.getByLabel("Task note (optional)").fill(note);
  await page.getByRole("button", { name: "Save task" }).click();
  await expect(row.getByText("Jordan Ellis")).toBeVisible();

  const resolution = "Synthetic referral review assigned and completed.";
  await row.getByRole("button", { name: "Manage" }).click();
  await page.getByLabel("Resolution (optional)").fill(resolution);
  await page.getByRole("button", { name: "Save task" }).click();
  await expect(row).toHaveCount(0);
  await page.getByLabel("Open only").uncheck();
  await expect(row.getByText(resolution)).toBeVisible();
  const updated = await request.get(`/api/cases/${id}`);
  expect(updated.ok()).toBe(true);
  const saved = await updated.json();
  expect(saved.tasks).toMatchObject([{ id: tasks[0].id, resolution, resolvedAt: expect.any(Number) }]);
  expect(saved.audit).toEqual(expect.arrayContaining([
    expect.objectContaining({ action: "Task updated", target: tasks[0].id, at: expect.any(Number) }),
    expect.objectContaining({ action: "Task note added", target: tasks[0].id, reason: note, at: expect.any(Number) }),
    expect.objectContaining({ action: "Task resolved", target: tasks[0].id, at: expect.any(Number) }),
  ]));
  expect(saved.outcome).toBeNull();
});
