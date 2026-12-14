import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { serveApi } from "../../test/api";
import { axeViolations, renderWithProviders } from "../../test/render";
import RunsPage from "./RunsPage";

vi.mock("../../api/client", () => import("../../test/api"));

afterEach(() => {
  vi.unstubAllGlobals();
});

const run = {
  id: "r1",
  workflowId: "w1",
  status: "succeeded",
  startedAt: "2026-12-14T09:00:01Z",
  finishedAt: "2026-12-14T09:00:02Z",
  nodes: [{ id: "nr1", nodeId: "n1", status: "succeeded", outputs: { message: "It is 09:00" } }],
};

describe("RunsPage", () => {
  it("affiche les runs avec le nom du workflow et le résultat de chaque nœud", async () => {
    serveApi({ "GET /runs": [run], "GET /workflows": [{ id: "w1", name: "Morning" }] });
    renderWithProviders(<RunsPage />);

    expect(await screen.findByText("Morning", { selector: "span" })).toBeInTheDocument();
    await userEvent.click(screen.getByText("Morning", { selector: "span" }));
    expect(screen.getByText("It is 09:00")).toBeVisible();
    expect(screen.getAllByText("Succeeded")).toHaveLength(2);
  });

  it("filtre par workflow depuis l'adresse", async () => {
    const calls = serveApi({
      "GET /runs?workflowId=w1": [],
      "GET /workflows": [{ id: "w1", name: "Morning" }],
    });
    renderWithProviders(<RunsPage />, { route: "/runs?workflow=w1" });

    expect(await screen.findByText(/No run yet/)).toBeInTheDocument();
    expect(calls.map((c) => c.path)).toContain("/runs?workflowId=w1");
  });

  it("n'a pas de violation d'accessibilité détectable", async () => {
    serveApi({ "GET /runs": [run], "GET /workflows": [] });
    const { container } = renderWithProviders(<RunsPage />);
    await screen.findByText("Deleted workflow");

    expect(await axeViolations(container)).toEqual([]);
  });
});
