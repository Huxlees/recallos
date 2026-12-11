import { randomUUID } from "node:crypto";
import { expect, test } from "@playwright/test";
import { staffSession } from "./staff-fixture";

test("patient directory validates contacts, scopes duplicates, and records consent changes", async ({ request, playwright, baseURL }) => {
  const { headers } = await staffSession(request, "coordinator");
  const externalId = `R04-${randomUUID()}`;
  const patient = { name: "Synthetic Directory Check", externalId, email: "patient@example.test", phone: "+12025550100",
    preferredChannel: "Sms", consent: true };
  expect((await request.post("/api/patients", { headers, data: { ...patient, phone: "invalid" } })).status()).toBe(400);
  const created = await request.post("/api/patients", { headers, data: patient });
  expect(created.ok()).toBe(true);
  const { id } = await created.json();
  expect((await request.post("/api/patients", { headers, data: { ...patient, externalId: externalId.toLowerCase() } })).status()).toBe(409);
  expect((await request.put(`/api/patients/${id}`, { headers, data: { ...patient, consent: false, preferredChannel: "Email" } })).ok()).toBe(true);
  const found = await request.get(`/api/patients?q=${externalId}`);
  expect(await found.json()).toMatchObject({ total: 1, items: [{ id, consent: false, preferredChannel: "Email" }] });
  const { timeline } = await (await request.get(`/api/patients/${id}`)).json();
  expect(timeline).toEqual(expect.arrayContaining([
    expect.objectContaining({ action: "Contact consent recorded", reason: "Contact consent withheld.", actor: expect.any(String), at: expect.any(Number) }),
    expect.objectContaining({ action: "Contact preference recorded", reason: "Preferred channel set to Email.", actor: expect.any(String), at: expect.any(Number) }),
  ]));

  const page1 = await (await request.get("/api/patients?page=1")).json();
  const page2 = await (await request.get("/api/patients?page=2")).json();
  expect(page1.items).toHaveLength(20);
  expect(page2.items).toHaveLength(20);
  expect(new Set([...page1.items, ...page2.items].map(item => item.id)).size).toBe(40);
  expect((await (await request.get("/api/patients?page=1")).json()).items).toEqual(page1.items);

  const secondClinic = await playwright.request.newContext({ baseURL });
  try {
    const other = await staffSession(secondClinic, "juniper");
    expect((await secondClinic.get(`/api/patients/${id}`)).status()).toBe(404);
    expect((await secondClinic.post("/api/patients", { headers: other.headers, data: patient })).ok()).toBe(true);
  } finally { await secondClinic.dispose(); }
});

test("follow-up work supports every category, audited reassignment, and guarded state changes", async ({ request, playwright, baseURL }) => {
  const { id: coordinator, headers } = await staffSession(request, "coordinator");
  const patient = (await (await request.get("/api/patients?q=SYN-002")).json()).items[0];
  const team = await (await request.get("/api/staff")).json();
  const reviewer = team.find((worker: { clinicRole: string }) => worker.clinicRole === "Doctor / Reviewer").id;
  const analyst = team.find((worker: { clinicRole: string }) => worker.clinicRole === "Read-only Analyst").id;
  const key = randomUUID();
  const form = { patientId: patient.id, title: `R05 ${key}`, category: "Consultation", priority: "High",
    dueAt: new Date(Date.now() + 172_800_000).toISOString(), assigneeId: coordinator };
  const anotherClinic = await playwright.request.newContext({ baseURL });
  try {
    const other = await staffSession(anotherClinic, "juniper");
    expect((await request.post("/api/cases", { headers, data: { ...form, assigneeId: other.id } })).status()).toBe(400);
  } finally { await anotherClinic.dispose(); }
  expect((await request.post("/api/cases", { headers, data: { ...form, dueAt: "invalid" } })).status()).toBe(400);
  expect((await request.post("/api/cases", { headers, data: { ...form, assigneeId: analyst } })).status()).toBe(400);

  const categories = ["Consultation", "Diagnostic", "Referral", "Callback", "Administrative"];
  for (const category of categories) {
    const created = await request.post("/api/cases", { headers, data: { ...form, category, title: `${category} ${form.title}` } });
    expect(created.ok()).toBe(true);
  }
  const result = await (await request.get(`/api/cases?q=${key}`)).json();
  expect(result.total).toBe(5);
  expect(result.items.map((item: { category: string }) => item.category).sort()).toEqual(categories.sort());
  const id = result.items.find((item: { category: string }) => item.category === "Consultation").id;
  const getCase = async () => (await request.get(`/api/cases/${id}`)).json();
  const version = (await getCase()).followUp.version;
  const change = { ...form, assigneeId: reviewer, priority: "Standard", version };
  expect((await request.put(`/api/cases/${id}`, { headers, data: change })).ok()).toBe(true);
  expect((await request.put(`/api/cases/${id}`, { headers, data: { ...change, title: "Stale edit" } })).status()).toBe(409);
  expect((await getCase()).followUp).toMatchObject({ title: form.title, assigneeId: reviewer, priority: "Standard" });

  const action = (verb: string) => request.post(`/api/cases/${id}/actions/${verb}`, { headers, data: { reason: "Synthetic workflow verification." } });
  expect((await action("resume")).status()).toBe(409);
  expect((await action("pause")).ok()).toBe(true);
  expect((await getCase()).followUp.paused).toBe(true);
  expect((await action("review-contact")).status()).toBe(409);
  expect((await action("resume")).ok()).toBe(true);
  expect((await action("cancel")).ok()).toBe(true);
  expect((await action("pause")).status()).toBe(409);
  const cancelled = await getCase();
  expect(cancelled.followUp).toMatchObject({ state: "Cancelled", paused: false, assigneeId: reviewer });
  expect(cancelled.audit.map((event: { action: string }) => event.action)).toEqual(expect.arrayContaining(
    ["Case reassigned", "Case paused", "Case resumed", "Case cancelled"]));
});
