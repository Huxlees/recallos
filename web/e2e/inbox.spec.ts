import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("staff link, assign, and override a synthetic reply with a persisted decision", async ({ playwright, baseURL, request }) => {
  const { headers } = await staffSession(request);
  const reviewer = await playwright.request.newContext({ baseURL });
  try {
    const { headers: reviewHeaders, id: reviewerId } = await staffSession(reviewer, "reviewer");
    const patients = await request.get("/api/patients?q=SYN-001");
    expect(patients.ok()).toBe(true);
    const { items: [patient] } = await patients.json();
    const created = await request.post("/api/cases", {
      headers,
      data: { patientId: patient.id, title: "Synthetic inbox override", category: "Callback", priority: "Standard",
        dueAt: new Date(Date.now() + 86_400_000).toISOString() },
    });
    expect(created.ok()).toBe(true);
    const { id: caseId } = await created.json();

    const inbound = { eventId: randomUUID(), caseId, patientExternalId: "SYN-NOT-MATCHED", body: "Maybe, I am not sure." };
    const received = await request.post("/api/replies", { headers, data: inbound });
    expect(received.ok()).toBe(true);
    const { reply } = await received.json();
    expect(reply).toMatchObject({ caseId: null, intent: "Ambiguous", suggestedAction: "Escalate", reviewedAt: null });
    const { id } = reply;

    const decision = { intent: "Callback", action: "Callback", note: "Synthetic reviewer confirmed the requested callback." };
    expect((await reviewer.post(`/api/replies/${id}/review`, { headers: reviewHeaders, data: decision })).status()).toBe(400);
    const link = (patientExternalId: string) => request.post(`/api/replies/${id}/match`, {
      headers, data: { caseId, patientExternalId, reason: "Confirmed own clinic synthetic identifier." },
    });
    expect((await link(inbound.patientExternalId)).status()).toBe(409);
    expect((await link(patient.externalId)).ok()).toBe(true);

    const assigned = await request.post(`/api/replies/${id}/assign`, { headers, data: { staffId: reviewerId } });
    expect(assigned.ok()).toBe(true);
    expect(await assigned.json()).toMatchObject({ id, caseId, assigneeId: reviewerId });
    const result = await reviewer.post(`/api/replies/${id}/review`, { headers: reviewHeaders, data: decision });
    expect(result.ok()).toBe(true);
    expect(await result.json()).toMatchObject({ intent: "Ambiguous", suggestedAction: "Escalate", reviewedIntent: "Callback",
      approvedAction: "Callback", reviewedBy: "Jordan Ellis", reviewedAt: expect.any(Number), reviewNote: decision.note });
    expect((await reviewer.post(`/api/replies/${id}/review`, { headers: reviewHeaders, data: decision })).status()).toBe(409);

    const details = await request.get(`/api/cases/${caseId}`);
    expect(details.ok()).toBe(true);
    const { audit, tasks, outcome } = await details.json();
    expect(audit).toEqual(expect.arrayContaining([
      expect.objectContaining({ action: "Reply matched", at: expect.any(Number) }),
      expect.objectContaining({ action: "Reply assigned", at: expect.any(Number) }),
      expect.objectContaining({ action: "Reply reviewed", actor: "Jordan Ellis", at: expect.any(Number) }),
    ]));
    expect(tasks).toHaveLength(1);
    expect(tasks[0]).toMatchObject({ title: "Schedule callback", reason: decision.note, escalated: false });
    expect(outcome).toBeNull();
  } finally {
    await reviewer.dispose();
  }
});

test("simultaneous staff reviews retain one decision and audit record", async ({ request }) => {
  const { headers } = await staffSession(request);
  const received = await request.post("/api/replies", {
    headers,
    data: { eventId: randomUUID(), body: "Maybe, I am not sure." },
  });
  expect(received.ok()).toBe(true);
  const { reply: { id } } = await received.json();
  const review = () => request.post(`/api/replies/${id}/review`, {
    headers,
    data: { intent: "Ambiguous", action: "Escalate", note: "Synthetic reviewer kept this reply unlinked." },
  });
  const responses = await Promise.all([review(), review()]);
  expect(responses.map(response => response.status()).sort((left, right) => left - right)).toEqual([200, 409]);
  const history = await request.get("/api/audit");
  expect(history.ok()).toBe(true);
  const { items } = await history.json();
  expect(items.filter((event: { action: string; target: string }) => event.action === "Reply reviewed" && event.target === id))
    .toHaveLength(1);
});
