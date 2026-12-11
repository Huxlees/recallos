import { expect, type APIRequestContext } from "@playwright/test";

export async function staffSession(request: APIRequestContext, account = "admin") {
  const csr = await request.get("/api/auth/csrf");
  expect(csr.ok()).toBe(true);
  const { token } = await csr.json();
  const login = await request.post("/api/auth/login", {
    headers: { "X-Recall-CSRF": token },
    data: { email: `${account}@recallos.test`, password: "RecallDemo2026!" },
  });
  expect(login.ok()).toBe(true);
  const profile = await request.get("/api/session");
  expect(profile.ok()).toBe(true);
  const { csrf, id } = await profile.json() as { csrf: string; id: string };
  return { headers: { "X-Recall-CSRF": csrf }, id };
}
