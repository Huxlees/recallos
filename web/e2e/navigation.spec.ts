import { expect, test } from "@playwright/test";

test("the synthetic staff console exposes every primary screen by keyboard", async ({ page }) => {
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "Sign in to RecallOS" })).toBeVisible();
  await page.getByRole("button", { name: "Use synthetic demo" }).click();
  const content = page.getByRole("main");
  await expect(content.getByRole("heading", { level: 1, name: "Command center" })).toBeVisible();
  const skip = page.getByRole("link", { name: "Skip to content" });
  await skip.focus();
  await page.keyboard.press("Enter");
  await expect(content).toBeFocused();

  const screens = [
    ["Patients", "Patients"], ["Follow-up queue", "Follow-up work queue"], ["Response inbox", "Response inbox"],
    ["Escalations", "Escalation center"], ["Staff tasks", "Staff tasks"], ["Scheduling", "Scheduling"],
    ["Recovery automation", "Recovery automation"], ["Communications", "Communication center"], ["Analytics", "Analytics"],
    ["Workflow policies", "Workflow policies"], ["Evaluation lab", "Evaluation lab"], ["Integrations", "Integration center"],
    ["User management", "User management"], ["Audit center", "Audit center"], ["Settings", "Settings"],
    ["Command center", "Command center"],
  ];
  const navigation = page.getByRole("navigation", { name: "Main navigation" });
  for (const [link, title] of screens) {
    await test.step(title, async () => {
      const target = navigation.getByRole("link", { name: link, exact: true });
      await target.focus();
      await page.keyboard.press("Enter");
      await expect(content.getByRole("heading", { level: 1, name: title, exact: true })).toBeVisible();
      await expect(target).toHaveAttribute("aria-current", "page");
      await expect(content).toBeFocused();
      await expect(content.getByRole("status")).toHaveCount(0);
      await expect(content.getByRole("alert")).toHaveCount(0);
    });
  }
});

test("the patient directory distinguishes loading, empty results, and a retryable API error", async ({ page }) => {
  await page.goto("/");
  await page.getByRole("button", { name: "Use synthetic demo" }).click();
  await expect(page.getByRole("heading", { name: "Command center" })).toBeVisible();

  let completeFirstRequest: () => void = () => {};
  const firstRequestReady = new Promise<void>(resolve => { completeFirstRequest = resolve; });
  let requests = 0;
  const isPatientList = (url: URL) => url.pathname === "/api/patients";
  await page.route(isPatientList, async route => {
    requests++;
    if (requests === 1) {
      await firstRequestReady;
      await route.fulfill({ json: { items: [], total: 0, page: 1, pageSize: 20 } });
      return;
    }
    await route.fulfill({ status: 503, json: { detail: "Synthetic patient directory outage." } });
  });
  await page.getByRole("navigation").getByRole("link", { name: "Patients", exact: true }).click();
  const content = page.getByRole("main");
  await expect(content.getByRole("status")).toHaveText(/Loading/);
  completeFirstRequest();
  await expect(content.getByRole("status")).toHaveCount(0);
  await expect(content).toContainText(/No patients/);

  await content.getByRole("searchbox").fill("Synthetic query");
  await expect(content.getByRole("alert")).toContainText("Synthetic patient directory outage.");
  await page.unroute(isPatientList);
  await content.getByRole("button", { name: "Try again" }).click();
  await expect(content.getByRole("alert")).toHaveCount(0);
});
