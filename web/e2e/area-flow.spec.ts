import { test } from "@playwright/test";

// Parcours complet du sujet. À écrire quand l'inscription, la connexion d'un service et la création
// d'une AREA existeront dans le web : retirer alors test.fixme.
test.fixme("inscription → connexion d'un service → création d'une AREA", async ({
  page,
}) => {
  // 1. /register : créer un compte, puis se connecter sur /login.
  // 2. /connections : connecter un service (Timer ou Météo, sans OAuth).
  // 3. /workflows/new : choisir un trigger « every_day_at » et une réaction, enregistrer.
  // 4. /workflows : la nouvelle AREA apparaît dans la liste.
  await page.goto("/register");
});
