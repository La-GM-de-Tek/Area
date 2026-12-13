import { screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { axeViolations, renderWithProviders } from "../../test/render";
import ConnectionsPage from "./ConnectionsPage";

// Le vrai client capture fetch au chargement et utilise une URL relative (/api), que Node refuse.
// On garde openapi-fetch mais avec une URL absolue et un fetch lu à chaque appel, pour pouvoir le simuler.
vi.mock("../../api/client", async () => {
  const { default: createClient } = await import("openapi-fetch");
  return {
    api: createClient({
      baseUrl: "http://localhost/api",
      fetch: (request) => globalThis.fetch(request),
    }),
  };
});

// Réponse /about.json minimale, au format de docs/schemas/about.schema.json.
const about = {
  client: { host: "127.0.0.1" },
  server: {
    current_time: 1765620000,
    services: [
      {
        name: "timer",
        actions: [
          { name: "every_day_at", description: "", parameters: [] },
          { name: "date_reached", description: "", parameters: [] },
        ],
        reactions: [],
      },
    ],
  },
};

function mockFetch(response: Response) {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => response),
  );
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("ConnectionsPage", () => {
  it("liste les services du catalogue", async () => {
    mockFetch(Response.json(about));
    renderWithProviders(<ConnectionsPage />);

    expect(
      await screen.findByRole("heading", { level: 2, name: "timer" }),
    ).toBeInTheDocument();
    expect(screen.getByText("2 actions, 0 reactions")).toBeInTheDocument();
  });

  it("annonce une erreur quand le serveur ne répond pas", async () => {
    mockFetch(new Response(null, { status: 503 }));
    renderWithProviders(<ConnectionsPage />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Could not reach the server.",
    );
  });

  it("n'a pas de violation d'accessibilité détectable", async () => {
    mockFetch(Response.json(about));
    const { container } = renderWithProviders(<ConnectionsPage />);
    await screen.findByRole("heading", { level: 2, name: "timer" });

    expect(await axeViolations(container)).toEqual([]);
  });
});
