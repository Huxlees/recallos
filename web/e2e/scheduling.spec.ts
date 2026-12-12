import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("scheduling conflicts preserve the booking and only authorized staff can verify a disposition", async ({ request, baseURL, playwright }) => {
  const { headers, id: staffId } = await staffSession(request);
  const scheduler = await playwright.request.newContext({ baseURL });
  try {
    const { headers: scheduleHeaders } = await staffSession(scheduler, "frontdesk");
    const patients = await request.get("/api/patients?q=SYN-001");
    expect(patients.ok()).toBe(true);
    const { items: [patient] } = await patients.json();
    const start = Date.now() + 36 * 60 * 60 * 1000;
    const end = start + 30 * 60 * 1000;
    const clinicCase = async (title: string) => {
      const result = await request.post("/api/cases", { headers, data: { patientId: patient.id, title,
        category: "Consultation", priority: "Standard", dueAt: new Date(start).toISOString() } });
      expect(result.ok()).toBe(true);
      return (await result.json()).id as string;
    };
    const firstCaseId = await clinicCase("Synthetic schedule conflict fixture");
    const secondCaseId = await clinicCase("Synthetic schedule adjacency fixture");
    const book = (caseId: string, starts: number, ends: number, appointmentId?: string) =>
      scheduler.post(`/api/cases/${caseId}/schedule`, { headers: scheduleHeaders, data: {
        staffId, kind: "Callback", startsAt: new Date(starts).toISOString(), endsAt: new Date(ends).toISOString(), appointmentId,
      } });

    const original = await book(firstCaseId, start, end);
    expect(original.ok()).toBe(true);
    const { id: originalId } = await original.json();
    expect((await book(secondCaseId, start, end)).status()).toBe(409);
    const adjacent = await book(secondCaseId, end, end + 30 * 60 * 1000);
    expect(adjacent.ok()).toBe(true);
    expect((await book(firstCaseId, end, end + 10 * 60 * 1000, originalId)).status()).toBe(409);
    const details = await request.get(`/api/cases/${firstCaseId}`);
    expect(details.ok()).toBe(true);
    expect(await details.json()).toMatchObject({ appointments: [{ id: originalId, startsAt: start, endsAt: end }], outcome: null });

    const moved = await book(firstCaseId, start - 60 * 60 * 1000, start - 30 * 60 * 1000, originalId);
    expect(moved.ok()).toBe(true);
    expect(await moved.json()).toMatchObject({ id: originalId, startsAt: start - 60 * 60 * 1000 });
    expect((await scheduler.put(`/api/appointments/${originalId}/status`, {
      headers: scheduleHeaders, data: { status: "Completed", reason: "Synthetic premature attendance check." },
    })).status()).toBe(409);

    const evidence = { kind: "AppointmentScheduled", evidence: "SYNTHETIC-CALENDAR-12", source: "Local calendar fixture" };
    const outcomes = `/api/cases/${firstCaseId}/outcomes`;
    expect((await scheduler.post(outcomes, { headers: scheduleHeaders, data: evidence })).status()).toBe(403);
    expect((await request.post(outcomes, { headers, data: { ...evidence, evidence: "" } })).status()).toBe(400);
    const verified = await request.post(outcomes, { headers, data: evidence });
    expect(verified.ok()).toBe(true);
    expect(await verified.json()).toMatchObject({ ...evidence, verifiedBy: "Maya Rao", verifiedAt: expect.any(Number) });
    const closed = await request.get(`/api/cases/${firstCaseId}`);
    expect(closed.ok()).toBe(true);
    expect(await closed.json()).toMatchObject({ followUp: { state: "Closed" }, appointments: [{ status: "Scheduled" }] });
  } finally {
    await scheduler.dispose();
  }
});

test("competing staff bookings leave one durable appointment and permit a later cancellation", async ({ request }) => {
  const { headers, id: staffId } = await staffSession(request);
  const { items: [patient] } = await (await request.get("/api/patients?q=SYN-001")).json();
  const start = Date.now() + 78 * 60 * 60 * 1000;
  const startsAt = new Date(start).toISOString();
  const endsAt = new Date(start + 1_800_000).toISOString();
  const ids = [];
  for (const title of ["Concurrent synthetic booking A", "Concurrent synthetic booking B"]) {
    const entry = await request.post("/api/cases", { headers, data: {
      patientId: patient.id, title, category: "Callback", priority: "Standard", dueAt: startsAt,
    } });
    expect(entry.ok()).toBe(true);
    ids.push((await entry.json()).id);
  }
  const results = await Promise.all(ids.map(id => request.post(`/api/cases/${id}/schedule`, {
    headers, data: { staffId, kind: "Callback", startsAt, endsAt },
  })));
  expect(results.map(item => item.status()).sort((a, b) => a - b)).toEqual([200, 409]);
  const records = await Promise.all(ids.map(async id => (await (await request.get(`/api/cases/${id}`)).json()).appointments));
  const [booking] = records.flat();
  expect(records.flat()).toHaveLength(1);
  const cancelled = await request.put(`/api/appointments/${booking.id}/status`, {
    headers, data: { status: "Cancelled", reason: "Synthetic calendar cancellation." },
  });
  expect(cancelled.ok()).toBe(true);
  expect(await cancelled.json()).toMatchObject({ status: "Cancelled" });
  const caseAfter = await (await request.get(`/api/cases/${booking.caseId}`)).json();
  expect(caseAfter).toMatchObject({ followUp: { state: "NeedsReview" }, appointments: [{ status: "Cancelled" }], outcome: null });
});
