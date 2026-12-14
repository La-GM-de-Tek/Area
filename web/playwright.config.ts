import { defineConfig, devices } from "@playwright/test";

// Tests de bout en bout : un vrai navigateur contre la pile docker compose (web :8081, qui relaie /api vers le serveur).
// Lancement : docker compose up -d --build db server web, puis npm run e2e (autre URL via E2E_BASE_URL).
export default defineConfig({
  testDir: "./e2e",
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [["list"], ["html", { open: "never" }]] : "list",
  use: {
    baseURL: process.env.E2E_BASE_URL ?? "http://localhost:8081",
    locale: "en-US",
    trace: "retain-on-failure",
  },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
});
