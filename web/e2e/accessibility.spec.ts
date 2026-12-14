import AxeBuilder from "@axe-core/playwright";
import { expect, test } from "@playwright/test";
import { signInAsE2eUser } from "./auth";

// Dans un vrai navigateur, axe vérifie aussi le contraste des couleurs (impossible dans jsdom avec Vitest).
const pages = [
  "/login",
  "/register",
  "/workflows",
  "/workflows/new",
  "/connections",
  "/runs",
];

for (const path of pages) {
  test(`${path} respecte WCAG 2.1 AA (axe)`, async ({ page }) => {
    if (path !== "/login" && path !== "/register") {
      await signInAsE2eUser(page);
    }
    await page.goto(path);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();

    const { violations } = await new AxeBuilder({ page })
      .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"])
      .analyze();

    expect(
      violations.map(
        (v) =>
          `${v.id}: ${v.help} (${v.nodes.map((n) => n.target.join(" ")).join(", ")})`,
      ),
    ).toEqual([]);
  });
}
