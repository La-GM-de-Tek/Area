import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach } from "vitest";
import i18n from "i18next";
import "../i18n";

// Les tests vérifient les textes anglais, quelle que soit la langue de la machine.
await i18n.changeLanguage("en");

afterEach(() => {
  cleanup();
});
