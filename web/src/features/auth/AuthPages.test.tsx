import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { axeViolations, renderWithProviders } from "../../test/render";
import LoginPage from "./LoginPage";
import RegisterPage from "./RegisterPage";

describe("LoginPage", () => {
  it("affiche un formulaire de connexion utilisable au clavier", async () => {
    renderWithProviders(<LoginPage />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Log in" }),
    ).toBeInTheDocument();
    const username = screen.getByLabelText("Username");
    const password = screen.getByLabelText("Password");
    expect(password).toHaveAttribute("type", "password");
    expect(password).toHaveAttribute("autocomplete", "current-password");

    await userEvent.type(username, "alice");
    await userEvent.type(password, "s3cret");
    expect(username).toHaveValue("alice");
    expect(password).toHaveValue("s3cret");

    expect(screen.getByRole("button", { name: "Log in" })).toHaveAttribute(
      "type",
      "submit",
    );
    expect(screen.getByRole("link", { name: "Register" })).toHaveAttribute(
      "href",
      "/register",
    );
  });

  it("n'a pas de violation d'accessibilité détectable", async () => {
    const { container } = renderWithProviders(<LoginPage />);

    expect(await axeViolations(container)).toEqual([]);
  });
});

describe("RegisterPage", () => {
  it("affiche un formulaire d'inscription", () => {
    renderWithProviders(<RegisterPage />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Register" }),
    ).toBeInTheDocument();
    expect(screen.getByLabelText("Password")).toHaveAttribute(
      "autocomplete",
      "new-password",
    );
    expect(
      screen.getByRole("button", { name: "Create account" }),
    ).toHaveAttribute("type", "submit");
    expect(screen.getByRole("link", { name: "Log in" })).toHaveAttribute(
      "href",
      "/login",
    );
  });

  it("n'a pas de violation d'accessibilité détectable", async () => {
    const { container } = renderWithProviders(<RegisterPage />);

    expect(await axeViolations(container)).toEqual([]);
  });
});
