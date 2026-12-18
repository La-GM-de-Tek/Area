import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes } from "react-router";
import { afterEach, describe, expect, it, vi } from "vitest";
import { serveApi } from "../../test/api";
import { axeViolations, renderWithProviders } from "../../test/render";
import ConnectionCallbackPage from "./ConnectionCallbackPage";
import ConnectionsPage from "./ConnectionsPage";

vi.mock("../../api/client", () => import("../../test/api"));

// Réponse /about.json minimale, au format de docs/schemas/about.schema.json.
const about = {
  client: { host: "127.0.0.1" },
  server: {
    current_time: 1765620000,
    services: [
      {
        name: "timer",
        auth: "none",
        actions: [
          { name: "every_day_at", description: "", parameters: [] },
          { name: "date_reached", description: "", parameters: [] },
        ],
        reactions: [],
      },
      {
        name: "gmail",
        auth: "oauth2",
        actions: [{ name: "mail_received", description: "", parameters: [] }],
        reactions: [{ name: "send_mail", description: "", parameters: [] }],
      },
    ],
  },
};

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  sessionStorage.clear();
});

describe("ConnectionsPage", () => {
  it("liste les services du catalogue", async () => {
    serveApi({ "GET /about.json": about, "GET /connections": [] });
    renderWithProviders(<ConnectionsPage />);

    expect(await screen.findByRole("heading", { level: 2, name: "timer" })).toBeInTheDocument();
    expect(screen.getByText("2 actions, 0 reactions")).toBeInTheDocument();
  });

  it("propose de connecter seulement les services OAuth2", async () => {
    serveApi({ "GET /about.json": about, "GET /connections": [] });
    renderWithProviders(<ConnectionsPage />);

    expect(await screen.findByRole("button", { name: "Connect gmail" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Connect timer" })).not.toBeInTheDocument();
  });

  it("demande l'URL d'autorisation et y envoie le navigateur", async () => {
    const assign = vi.fn();
    vi.stubGlobal("location", { ...window.location, origin: "http://localhost:8081", assign });
    const calls = serveApi({
      "GET /about.json": about,
      "GET /connections": [],
      "POST /connections/gmail/authorize": { authorizationUrl: "https://accounts.google.com/o/oauth2/v2/auth?x=1" },
    });
    renderWithProviders(<ConnectionsPage />);

    await userEvent.click(await screen.findByRole("button", { name: "Connect gmail" }));

    await waitFor(() => expect(assign).toHaveBeenCalledWith("https://accounts.google.com/o/oauth2/v2/auth?x=1"));
    expect(calls.find((c) => c.method === "POST")?.body).toEqual({
      redirectUri: "http://localhost:8081/connections/callback",
    });
    expect(sessionStorage.getItem("area.connection.service")).toBe("gmail");
  });

  it("déconnecte un service connecté", async () => {
    let connected = true;
    const calls = serveApi({
      "GET /about.json": about,
      "GET /connections": () => (connected ? [{ service: "gmail", connectedAt: "2026-12-14T10:00:00Z" }] : []),
      "DELETE /connections/gmail": () => {
        connected = false;
        return new Response(null, { status: 204 });
      },
    });
    renderWithProviders(<ConnectionsPage />);

    await userEvent.click(await screen.findByRole("button", { name: "Disconnect gmail" }));

    expect(await screen.findByRole("button", { name: "Connect gmail" })).toBeInTheDocument();
    expect(calls.some((c) => c.method === "DELETE" && c.path === "/connections/gmail")).toBe(true);
  });

  it("annonce une erreur quand le serveur ne répond pas", async () => {
    serveApi({ "GET /about.json": new Response(null, { status: 503 }) });
    renderWithProviders(<ConnectionsPage />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Could not reach the server.");
  });

  it("annonce une erreur réseau comme un serveur injoignable", async () => {
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("Failed to fetch")));
    renderWithProviders(<ConnectionsPage />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Could not reach the server.");
  });

  it("distingue une erreur du serveur d'un serveur injoignable", async () => {
    serveApi({
      "GET /about.json": about,
      "GET /connections": [],
      "POST /connections/gmail/authorize": Response.json(
        { title: "An error occurred while processing your request.", status: 500 },
        { status: 500 },
      ),
    });
    renderWithProviders(<ConnectionsPage />);

    await userEvent.click(await screen.findByRole("button", { name: "Connect gmail" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("The server could not complete the request.");
  });

  it("n'a pas de violation d'accessibilité détectable", async () => {
    serveApi({ "GET /about.json": about, "GET /connections": [{ service: "gmail", connectedAt: "2026-12-14T10:00:00Z" }] });
    const { container } = renderWithProviders(<ConnectionsPage />);
    await screen.findByRole("button", { name: "Disconnect gmail" });

    expect(await axeViolations(container)).toEqual([]);
  });
});

describe("ConnectionCallbackPage", () => {
  const renderCallback = (query: string) =>
    renderWithProviders(
      <Routes>
        <Route path="/connections/callback" element={<ConnectionCallbackPage />} />
        <Route path="/connections" element={<p>services page</p>} />
      </Routes>,
      { route: `/connections/callback${query}` },
    );

  it("termine la connexion avec le code puis revient aux services", async () => {
    sessionStorage.setItem("area.connection.service", "gmail");
    const calls = serveApi({
      "POST /connections/gmail/complete": { service: "gmail", connectedAt: "2026-12-14T10:00:00Z" },
    });
    renderCallback("?code=one-time");

    expect(await screen.findByText("services page")).toBeInTheDocument();
    expect(calls[0].body).toEqual({ code: "one-time" });
  });

  it("explique un refus sur le service", async () => {
    serveApi({});
    renderCallback("?error=access_denied");

    expect(await screen.findByRole("alert")).toHaveTextContent("The connection was cancelled at the service.");
  });

  it("annonce un échec quand le code est refusé", async () => {
    sessionStorage.setItem("area.connection.service", "gmail");
    serveApi({ "POST /connections/gmail/complete": new Response(null, { status: 400 }) });
    renderCallback("?code=used");

    expect(await screen.findByRole("alert")).toHaveTextContent("The service could not be connected. Try again.");
  });
});
