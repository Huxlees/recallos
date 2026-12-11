import { randomUUID } from "node:crypto";
import { expect, test, type APIRequestContext } from "@playwright/test";

const seededPassword = "RecallDemo2026!";

async function login(request: APIRequestContext, email: string, password: string) {
  const guest = await request.get("/api/auth/csrf");
  expect(guest.ok()).toBe(true);
  const { token } = await guest.json();
  return request.post("/api/auth/login", { headers: { "X-Recall-CSRF": token }, data: { email, password } });
}

async function session(request: APIRequestContext) {
  const response = await request.get("/api/session");
  expect(response.ok()).toBe(true);
  return response.json();
}

test("all six staff roles receive their authorized API capabilities", async ({ playwright, baseURL }) => {
  const roles = [
    { account: "system", role: "System Administrator", coordinate: true, admin: true, verify: true, schedule: true },
    { account: "admin", role: "Clinic Administrator", coordinate: true, admin: true, verify: true, schedule: true },
    { account: "reviewer", role: "Doctor / Reviewer", coordinate: true, admin: false, verify: true, schedule: true },
    { account: "coordinator", role: "Patient Coordinator", coordinate: true, admin: false, verify: false, schedule: true },
    { account: "frontdesk", role: "Front Desk Staff", coordinate: false, admin: false, verify: false, schedule: true },
    { account: "analyst", role: "Read-only Analyst", coordinate: false, admin: false, verify: false, schedule: false },
  ];

  for (const role of roles) {
    await test.step(role.role, async () => {
      const request = await playwright.request.newContext({ baseURL });
      try {
        expect((await request.get("/api/session")).status()).toBe(401);
        expect((await login(request, `${role.account}@recallos.test`, seededPassword)).ok()).toBe(true);
        expect(await session(request)).toMatchObject({
          clinicRole: role.role,
          clinic: "Aster Community Clinic",
          timeZone: "Asia/Kolkata",
          canCoordinate: role.coordinate,
          canAdmin: role.admin,
          canVerify: role.verify,
          canSchedule: role.schedule,
        });
        expect((await request.get("/api/patients")).status()).toBe(role.coordinate ? 200 : 403);
        expect((await request.get("/api/settings")).status()).toBe(role.admin ? 200 : 403);
        expect((await request.get("/api/appointments")).status()).toBe(role.schedule ? 200 : 403);
      } finally {
        await request.dispose();
      }
    });
  }
});

test("password change, administrative reset, and disablement revoke staff access", async ({ playwright, baseURL }) => {
  const administrator = await playwright.request.newContext({ baseURL });
  const staff = await playwright.request.newContext({ baseURL });
  const secondSession = await playwright.request.newContext({ baseURL });
  const newLogin = await playwright.request.newContext({ baseURL });
  const email = `identity-check-${randomUUID()}@recallos.test`;
  const displayName = "Synthetic Identity Check";
  const role = "Patient Coordinator";
  const changedPassword = "SyntheticChanged2026!";
  const resetPassword = "SyntheticReset2026!";

  try {
    expect((await login(administrator, "admin@recallos.test", seededPassword)).ok()).toBe(true);
    const adminHeaders = { "X-Recall-CSRF": (await session(administrator)).csrf };
    const created = await administrator.post("/api/staff", {
      headers: adminHeaders,
      data: { displayName, email, role, password: seededPassword },
    });
    expect(created.ok()).toBe(true);
    const { id } = await created.json();

    expect((await login(staff, email, seededPassword)).ok()).toBe(true);
    const staffHeaders = { "X-Recall-CSRF": (await session(staff)).csrf };
    expect((await staff.post("/api/auth/password", {
      headers: staffHeaders,
      data: { current: seededPassword, newPassword: changedPassword },
    })).status()).toBe(204);
    expect((await login(secondSession, email, seededPassword)).status()).toBe(401);
    expect((await login(secondSession, email, changedPassword)).ok()).toBe(true);

    expect((await administrator.post(`/api/staff/${id}/password`, {
      headers: adminHeaders,
      data: { password: resetPassword },
    })).status()).toBe(204);
    expect((await staff.get("/api/session")).status()).toBe(401);
    expect((await secondSession.get("/api/session")).status()).toBe(401);
    expect((await login(newLogin, email, changedPassword)).status()).toBe(401);
    expect((await login(newLogin, email, resetPassword)).ok()).toBe(true);

    expect((await administrator.put(`/api/staff/${id}`, {
      headers: adminHeaders,
      data: { displayName, role, enabled: false },
    })).status()).toBe(204);
    expect((await newLogin.get("/api/session")).status()).toBe(401);
    expect((await login(newLogin, email, resetPassword)).status()).toBe(401);
  } finally {
    await Promise.all([administrator.dispose(), staff.dispose(), secondSession.dispose(), newLogin.dispose()]);
  }
});
