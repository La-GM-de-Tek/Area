import { fireEvent, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes } from "react-router";
import { afterEach, describe, expect, it, vi } from "vitest";
import { catalog, serveApi } from "../../test/api";
import { axeViolations, renderWithProviders } from "../../test/render";
import WorkflowBuilderPage from "./WorkflowBuilderPage";

vi.mock("../../api/client", () => import("../../test/api"));

afterEach(() => {
  vi.unstubAllGlobals();
});

function renderBuilder(route: string = "/workflows/new") {
  return renderWithProviders(
    <Routes>
      <Route path="/workflows/new" element={<WorkflowBuilderPage />} />
      <Route path="/workflows/:id" element={<WorkflowBuilderPage />} />
      <Route path="/workflows" element={<h1>Workflow list</h1>} />
    </Routes>,
    { route },
  );
}

async function chooseTrigger() {
  await userEvent.selectOptions(await screen.findByRole("combobox", { name: "Action" }), "timer.every_day_at");
  fireEvent.change(screen.getByLabelText("time"), { target: { value: "09:30" } });
}

describe("WorkflowBuilderPage", () => {
  it("crée un workflow à partir du catalogue, avec une valeur du déclencheur dans la réaction", async () => {
    const calls = serveApi({
      "GET /about.json": catalog,
      "POST /workflows": () => Response.json({ id: "w1" }, { status: 201 }),
    });
    renderBuilder();

    await userEvent.type(await screen.findByLabelText("Name"), "Morning");
    await chooseTrigger();
    await userEvent.click(screen.getByRole("button", { name: /Add a reaction/ }));
    await userEvent.selectOptions(screen.getByRole("combobox", { name: "REAction" }), "console.print");
    await userEvent.type(screen.getByLabelText("message"), "It is");
    const insert = screen.getByRole("group", { name: "Insert a value in message" });
    await userEvent.click(within(insert).getByRole("button", { name: "trigger.time" }));
    await userEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByRole("heading", { name: "Workflow list" })).toBeInTheDocument();
    expect(calls.find((c) => c.method === "POST")?.body).toEqual({
      name: "Morning",
      enabled: true,
      trigger: { type: "timer.every_day_at", params: { time: "09:30" } },
      main: [{ id: "n1", type: "console.print", params: { message: "It is {{ trigger.time }}" } }],
      then: [],
      else: [],
    });
  });

  it("ne propose que les valeurs des nœuds précédents", async () => {
    serveApi({ "GET /about.json": catalog });
    renderBuilder();
    await chooseTrigger();

    const add = screen.getByRole("button", { name: /Add a reaction/ });
    await userEvent.click(add);
    await userEvent.click(add);
    for (const select of screen.getAllByRole("combobox", { name: "REAction" })) {
      await userEvent.selectOptions(select, "console.print");
    }

    const [first, second] = screen.getAllByRole("group", { name: "Insert a value in message" });
    const names = (group: HTMLElement) => within(group).getAllByRole("button").map((b) => b.textContent);
    expect(names(first)).toEqual(["trigger.date", "trigger.time"]);
    expect(names(second)).toEqual(["trigger.date", "trigger.time", "n1.message"]);
  });

  it("envoie une condition et ses deux branches", async () => {
    const calls = serveApi({
      "GET /about.json": catalog,
      "POST /workflows": () => Response.json({ id: "w1" }, { status: 201 }),
    });
    renderBuilder();
    await userEvent.type(await screen.findByLabelText("Name"), "Branches");
    await chooseTrigger();
    await userEvent.click(screen.getByRole("button", { name: "Add a condition" }));
    await userEvent.type(screen.getByLabelText("Value"), "x");
    await userEvent.selectOptions(screen.getByLabelText("Test"), "exists");
    expect(screen.queryByLabelText("Compared to")).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: /Add a reaction \(If true\)/ }));
    await userEvent.selectOptions(screen.getByRole("combobox", { name: "REAction" }), "console.print");
    await userEvent.type(screen.getByLabelText("message"), "yes");
    await userEvent.click(screen.getByRole("button", { name: "Save" }));

    await screen.findByRole("heading", { name: "Workflow list" });
    expect(calls.find((c) => c.method === "POST")?.body).toMatchObject({
      main: [],
      condition: { left: "x", op: "exists" },
      then: [{ id: "n1", type: "console.print", params: { message: "yes" } }],
      else: [],
    });
  });

  it("affiche les erreurs du serveur à côté du champ concerné", async () => {
    serveApi({
      "GET /about.json": catalog,
      "POST /workflows": () =>
        Response.json(
          {
            title: "One or more validation errors occurred.",
            status: 400,
            errors: { "main[0].params.message": ["'n2' is not an earlier node."] },
          },
          { status: 400, headers: { "Content-Type": "application/problem+json" } },
        ),
    });
    renderBuilder();
    await userEvent.type(await screen.findByLabelText("Name"), "Bad");
    await chooseTrigger();
    await userEvent.click(screen.getByRole("button", { name: /Add a reaction/ }));
    await userEvent.selectOptions(screen.getByRole("combobox", { name: "REAction" }), "console.print");
    await userEvent.type(screen.getByLabelText("message"), "{{{{ n2.message }}");
    await userEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("The workflow could not be saved.");
    expect(screen.getByLabelText("message")).toHaveAccessibleDescription(
      expect.stringContaining("'n2' is not an earlier node."),
    );
  });

  it("modifie un workflow existant avec PUT", async () => {
    const calls = serveApi({
      "GET /about.json": catalog,
      "GET /workflows/w1": {
        id: "w1",
        name: "Frost",
        enabled: false,
        trigger: { type: "weather.temperature_below", params: { city: "Paris", threshold: "3" } },
        main: [{ id: "alert", type: "console.print", params: { message: "{{ trigger.city }}" } }],
        then: [],
        else: [],
      },
      "PUT /workflows/w1": { id: "w1" },
    });
    renderBuilder("/workflows/w1");

    expect(await screen.findByRole("heading", { level: 1, name: "Edit workflow" })).toBeInTheDocument();
    const city = await screen.findByLabelText("city");
    expect(city).toHaveValue("Paris");
    expect(screen.getByLabelText("threshold")).toHaveValue(3);
    await userEvent.clear(city);
    await userEvent.type(city, "Lyon");
    await userEvent.click(screen.getByRole("button", { name: "Save" }));

    await screen.findByRole("heading", { name: "Workflow list" });
    expect(calls.find((c) => c.method === "PUT")?.body).toEqual({
      name: "Frost",
      enabled: false,
      trigger: { type: "weather.temperature_below", params: { city: "Lyon", threshold: "3" } },
      main: [{ id: "alert", type: "console.print", params: { message: "{{ trigger.city }}" } }],
      then: [],
      else: [],
    });
  });

  it("n'a pas de violation d'accessibilité détectable", async () => {
    serveApi({ "GET /about.json": catalog });
    const { container } = renderBuilder();
    await chooseTrigger();
    await userEvent.click(screen.getByRole("button", { name: /Add a reaction/ }));
    await userEvent.selectOptions(screen.getByRole("combobox", { name: "REAction" }), "console.print");
    await userEvent.click(screen.getByRole("button", { name: "Add a condition" }));

    expect(await axeViolations(container)).toEqual([]);
  });
});
