import { describe, expect, it } from "@jest/globals";
import { render, screen } from "@testing-library/react-native";
import App from "./App";

describe("App", () => {
  it("affiche le titre AREA comme en-tête accessible", async () => {
    await render(<App />);

    expect(screen.getByRole("header", { name: "AREA" })).toBeOnTheScreen();
  });

  it("affiche le sous-titre", async () => {
    await render(<App />);

    expect(screen.getByText("WIP...")).toBeOnTheScreen();
  });
});
