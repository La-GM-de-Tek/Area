import { execFileSync } from "node:child_process";
import { expect, type Page, test } from "@playwright/test";

// Parcours complet contre la vraie pile docker compose, sans rien simuler.
// Sans SMTP_USER (cas de la CI et du .env.example), le serveur écrit le mail de confirmation dans ses logs :
// le test y lit le lien. Conteneur du serveur : area-server-1, ou E2E_SERVER_CONTAINER.
const SERVER_CONTAINER: string = process.env.E2E_SERVER_CONTAINER ?? "area-server-1";

async function confirmationToken(email: string): Promise<string> {
  const escaped: string = email.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
  const mail = new RegExp(`mail to ${escaped}[\\s\\S]*?/confirm\\?token=([A-Za-z0-9_-]+)`, "g");
  for (let attempt = 0; attempt < 20; attempt++) {
    const logs: string = execFileSync("docker", ["logs", SERVER_CONTAINER], {
      encoding: "utf8",
      stdio: ["ignore", "pipe", "pipe"],
    });
    const tokens: string[] = [...logs.matchAll(mail)].map((m) => m[1]);
    if (tokens.length > 0) return tokens[tokens.length - 1];
    await new Promise((resolve) => setTimeout(resolve, 500));
  }
  throw new Error(`Aucun mail de confirmation pour ${email} dans les logs de ${SERVER_CONTAINER}.`);
}

async function registerConfirmAndLogIn(page: Page) {
  const username: string = `e2e_${Date.now().toString(36)}`;
  const email: string = `${username}@example.com`;
  const password: string = "correct horse battery";

  await page.goto("/register");
  await page.getByLabel("Username").fill(username);
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page.getByRole("status")).toContainText(email);

  await page.goto(`/confirm?token=${await confirmationToken(email)}`);
  await expect(page.getByText("Your account is confirmed")).toBeVisible();

  await page.goto("/login");
  await page.getByLabel("Username").fill(username);
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Log in", exact: true }).click();
  await expect(page).toHaveURL(/\/workflows$/);
  await expect(page.getByText(`Signed in as ${username}`)).toBeVisible();
}

test("inscription → confirmation → connexion → création, désactivation et suppression d'une AREA", async ({
  page,
}) => {
  await registerConfirmAndLogIn(page);
  await expect(page.getByText(/No workflow yet/)).toBeVisible();

  await page.getByRole("link", { name: "New workflow" }).click();
  await page.getByLabel("Name", { exact: true }).fill("Bonjour quotidien");
  await page.getByLabel("Action", { exact: true }).selectOption("timer.every_day_at");
  await page.getByLabel("time", { exact: true }).fill("09:30");
  await page.getByRole("button", { name: /Add a reaction/ }).click();
  await page.getByLabel("REAction", { exact: true }).selectOption("console.print");
  await page.getByLabel("message", { exact: true }).fill("Il est");
  await page
    .getByRole("group", { name: "Insert a value in message" })
    .getByRole("button", { name: "trigger.time" })
    .click();
  await expect(page.getByLabel("message", { exact: true })).toHaveValue("Il est {{ trigger.time }}");
  await page.getByRole("button", { name: "Save" }).click();

  await expect(page).toHaveURL(/\/workflows$/);
  await expect(page.getByRole("heading", { level: 2, name: "Bonjour quotidien" })).toBeVisible();
  await expect(page.getByText("When timer · every day at · 1 reaction")).toBeVisible();

  const toggle = page.getByRole("switch", { name: "Enabled Bonjour quotidien" });
  const patched = page.waitForResponse((r) => r.request().method() === "PATCH" && r.url().includes("/api/workflows/"));
  await toggle.uncheck();
  expect((await patched).status()).toBe(200);
  await page.reload();
  await expect(toggle).not.toBeChecked();

  page.once("dialog", (dialog) => dialog.accept());
  await page.getByRole("button", { name: "Delete Bonjour quotidien" }).click();
  await expect(page.getByText(/No workflow yet/)).toBeVisible();
});
