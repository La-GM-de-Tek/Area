import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { axeViolations, renderWithProviders } from "../../test/render";
import WorkflowBuilderPage from "./WorkflowBuilderPage";

describe("WorkflowBuilderPage", () => {
  it("présente les étapes du builder dans l'ordre", () => {
    renderWithProviders(<WorkflowBuilderPage />);

    expect(
      screen.getByRole("heading", { level: 1, name: "New workflow" }),
    ).toBeInTheDocument();
    const steps = screen
      .getAllByRole("heading", { level: 2 })
      .map((h) => h.textContent);
    expect(steps).toEqual(["Trigger", "Reactions", "Condition"]);
    expect(screen.getByRole("button", { name: "Save" })).toBeInTheDocument();
  });

  it("n'a pas de violation d'accessibilité détectable", async () => {
    const { container } = renderWithProviders(<WorkflowBuilderPage />);

    expect(await axeViolations(container)).toEqual([]);
  });
});
