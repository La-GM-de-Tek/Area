import { fireEvent, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { serveApi } from "../../test/api";
import { axeViolations, renderWithProviders } from "../../test/render";
import WorkflowsPage from "./WorkflowsPage";

vi.mock("../../api/client", () => import("../../test/api"));

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const workflow = {
  id: "w1",
  name: "Morning",
  enabled: true,
  trigger: { type: "timer.every_day_at", params: { time: "09:00" } },
  main: [{ id: "n1", type: "console.print", params: { message: "hi" } }],
  condition: { left: "{{ trigger.time }}", op: "exists" },
  then: [{ id: "n2", type: "console.print", params: { message: "yes" } }],
  else: [],
};

describe("WorkflowsPage", () => {
  it("liste les workflows de l'utilisateur avec leur résumé", async () => {
    serveApi({ "GET /workflows": [workflow] });
    renderWithProviders(<WorkflowsPage />);

    expect(await screen.findByRole("heading", { level: 2, name: "Morning" })).toBeInTheDocument();
    expect(screen.getByText("When timer · every day at · 2 reactions · with a condition")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Edit Morning" })).toHaveAttribute("href", "/workflows/w1");
    expect(screen.getByRole("link", { name: "Runs Morning" })).toHaveAttribute("href", "/runs?workflow=w1");
  });

  it("invite à créer un premier workflow quand la liste est vide", async () => {
    serveApi({ "GET /workflows": [] });
    renderWithProviders(<WorkflowsPage />);

    expect(await screen.findByText(/No workflow yet/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "New workflow" })).toHaveAttribute("href", "/workflows/new");
  });

  it("désactive un workflow avec PATCH, sans que l'interrupteur revienne en arrière", async () => {
    let enabled = true;
    const calls = serveApi({
      "GET /workflows": () => [{ ...workflow, enabled }],
      "PATCH /workflows/w1": () => {
        enabled = false;
        return { ...workflow, enabled };
      },
    });
    renderWithProviders(<WorkflowsPage />);

    const toggle = await screen.findByRole("switch", { name: "Enabled Morning" });
    fireEvent.click(toggle);

    // Checked right away, before React Query tells the component the mutation is pending.
    expect(toggle).not.toBeChecked();
    await waitFor(() => expect(calls).toContainEqual({ method: "PATCH", path: "/workflows/w1", body: { enabled: false } }));
    await waitFor(() => expect(toggle).toBeEnabled());
    expect(toggle).not.toBeChecked();
  });

  it("supprime un workflow après confirmation", async () => {
    const calls = serveApi({
      "GET /workflows": [workflow],
      "DELETE /workflows/w1": () => new Response(null, { status: 204 }),
    });
    vi.spyOn(window, "confirm").mockReturnValue(true);
    renderWithProviders(<WorkflowsPage />);

    await userEvent.click(await screen.findByRole("button", { name: "Delete Morning" }));

    expect(window.confirm).toHaveBeenCalledWith("Delete the workflow “Morning” and its runs?");
    await waitFor(() => expect(calls.some((c) => c.method === "DELETE")).toBe(true));
  });

  it("n'a pas de violation d'accessibilité détectable", async () => {
    serveApi({ "GET /workflows": [workflow] });
    const { container } = renderWithProviders(<WorkflowsPage />);
    await screen.findByRole("heading", { level: 2, name: "Morning" });

    expect(await axeViolations(container)).toEqual([]);
  });
});
