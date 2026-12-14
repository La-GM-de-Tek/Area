import type { Page } from "@playwright/test";

export async function signInAsE2eUser(page: Page) {
  await page.addInitScript(() => {
    localStorage.setItem(
      "area.session",
      JSON.stringify({
        token: "e2e-session-token",
        expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
      }),
    );
  });
  // Le vrai serveur refuserait le faux jeton (401, qui déconnecte).
  await page.route("**/api/workflows", (route) => route.fulfill({ json: [] }));
  await page.route("**/api/runs?*", (route) => route.fulfill({ json: [] }));
  await page.route("**/api/runs", (route) => route.fulfill({ json: [] }));
  await page.route("**/api/connections", (route) => route.fulfill({ json: [] }));
  await page.route("**/api/auth/me", (route) =>
    route.fulfill({
      json: {
        id: "00000000-0000-0000-0000-000000000001",
        username: "e2e-user",
        email: "e2e@example.com",
      },
    }),
  );
}
