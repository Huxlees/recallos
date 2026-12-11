import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("competing recovery runs dispatch once under the policy pinned to the case", async ({ request }) => {
  const { headers, id: assigneeId } = await staffSession(request);
  const key = randomUUID();
  const prior = (await (await request.get("/api/policies")).json()).find((policy: { active: boolean }) => policy.active);
  const patient = (await (await request.get("/api/patients?q=SYN-001")).json()).items[0];

  const response = await request.post("/api/policies", {
    headers,
    data: { name: `Recovery concurrency ${key}`, requireApproval: false, escalateOnFailure: true,
      leadMinutes: 0, retryMinutes: 10, maxAttempts: 2 },
  });
  expect(response.ok()).toBe(true);
  const pinnedPolicyId = (await response.json()).id;
  const due = new Date(Date.now() - 60_000).toISOString();
  const form = { patientId: patient.id, category: "Consultation", priority: "High", assigneeId, dueAt: due };
  let eligible: string;
  let paused: string;
  let future: string;
  try {
    eligible = await create(`Eligible ${key}`, due);
    paused = await create(`Paused ${key}`, due);
    future = await create(`Future ${key}`, new Date(Date.now() + 7_200_000).toISOString());
    expect((await request.post(`/api/cases/${paused}/actions/pause`, {
      headers, data: { reason: "Synthetic worker race fixture." },
    })).ok()).toBe(true);
  } finally {
    const restored = await request.post("/api/policies", {
      headers,
      data: { name: prior.name, requireApproval: prior.requireApproval, escalateOnFailure: prior.escalateOnFailure,
        leadMinutes: prior.leadMinutes, retryMinutes: prior.retryMinutes, maxAttempts: prior.maxAttempts },
    });
    expect(restored.ok()).toBe(true);
  }

  const runs = await Promise.all([
    request.post("/api/recovery/run", { headers }),
    request.post("/api/recovery/run", { headers }),
  ]);
  for (const run of runs) expect(run.ok()).toBe(true);
  const detail = await (await request.get(`/api/cases/${eligible}`)).json();
  expect(detail.followUp).toMatchObject({ state: "AwaitingResponse", policyId: pinnedPolicyId });
  expect(detail.attempts).toHaveLength(1);
  expect(detail.outcome).toBeNull();
  expect(detail.audit.filter((entry: { action: string }) => entry.action === "Contact attempt recorded")).toHaveLength(1);
  expect((await (await request.get(`/api/cases/${paused}`)).json()).followUp).toMatchObject({ paused: true, attemptCount: 0 });
  expect((await (await request.get(`/api/cases/${future}`)).json()).followUp).toMatchObject({ state: "Pending", attemptCount: 0 });

  async function create(title: string, dueAt: string) {
    const result = await request.post("/api/cases", { headers, data: { ...form, title, dueAt } });
    expect(result.ok()).toBe(true);
    return (await result.json()).id as string;
  }
});
