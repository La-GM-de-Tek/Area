import { expect, test } from "@playwright/test";
import { signInAsE2eUser } from "./auth";

test("la page Services affiche le catalogue renvoyé par le serveur", async ({
  page,
}) => {
  await signInAsE2eUser(page);
  await page.goto("/connections");

  await expect(
    page.getByRole("heading", { level: 1, name: "Services" }),
  ).toBeVisible();
  // Données réelles : web → nginx (/api) → serveur → /about.json.
  await expect(
    page.getByRole("heading", { level: 2, name: "timer" }),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { level: 2, name: "weather" }),
  ).toBeVisible();
});

test("la navigation principale mène aux pages de l'application", async ({
  page,
}) => {
  await signInAsE2eUser(page);
  await page.goto("/");
  await expect(page).toHaveURL(/\/workflows$/);

  const nav = page.getByRole("navigation", { name: "Main" });
  await nav.getByRole("link", { name: "Services" }).click();
  await expect(page).toHaveURL(/\/connections$/);
  await nav.getByRole("link", { name: "Runs" }).click();
  await expect(
    page.getByRole("heading", { level: 1, name: "Runs" }),
  ).toBeVisible();

  await page.getByRole("link", { name: "Workflows" }).click();
  await page.getByRole("link", { name: "New workflow" }).click();
  await expect(page).toHaveURL(/\/workflows\/new$/);
});

test("l'interface passe en français", async ({ page }) => {
  await page.goto("/login");

  await page.getByRole("combobox", { name: "Language" }).selectOption("fr");

  await expect(page.locator("html")).toHaveAttribute("lang", "fr");
  await expect(page.getByRole("heading", { level: 1 })).not.toHaveText(
    "Log in",
  );
});
