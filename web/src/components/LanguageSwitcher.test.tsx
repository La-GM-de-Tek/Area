import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "i18next";
import { afterEach, describe, expect, it } from "vitest";
import { renderWithProviders } from "../test/render";
import LanguageSwitcher from "./LanguageSwitcher";

afterEach(async () => {
  await i18n.changeLanguage("en");
});

describe("LanguageSwitcher", () => {
  it("passe l'interface en français et met à jour <html lang>", async () => {
    renderWithProviders(<LanguageSwitcher />);

    await userEvent.selectOptions(
      screen.getByRole("combobox", { name: "Language" }),
      "fr",
    );

    expect(i18n.resolvedLanguage).toBe("fr");
    expect(document.documentElement.lang).toBe("fr");
  });
});
