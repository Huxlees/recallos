import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "e2e",
  fullyParallel: false,
  workers: 1,
  reporter: "list",
  use: {
    baseURL: process.env.RECALLOS_TEST_URL ?? "http://127.0.0.1:5080",
    trace: "retain-on-failure",
    ...devices["Desktop Chrome"],
  },
});
