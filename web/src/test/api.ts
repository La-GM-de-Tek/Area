import createClient from "openapi-fetch";
import { vi } from "vitest";
import type { paths } from "../api/schema";

// Remplace src/api/client dans les tests : vi.mock("../../api/client", () => import("../../test/api")).
// Le vrai client capture fetch au chargement et utilise une URL relative (/api), que Node refuse.
export const api = createClient<paths>({
  baseUrl: "http://localhost/api",
  fetch: (request) => globalThis.fetch(request),
});

export type ApiCall = { method: string; path: string; body: unknown };
type Reply = unknown | ((call: ApiCall) => Response | unknown);

/**
 * Simule le serveur. Les clés sont « MÉTHODE /chemin?requête » (sans /api) ; une valeur est renvoyée en JSON 200,
 * une fonction peut renvoyer une Response. Renvoie la liste des appels reçus, dans l'ordre.
 */
export function serveApi(routes: Record<string, Reply>): ApiCall[] {
  const calls: ApiCall[] = [];
  vi.stubGlobal(
    "fetch",
    vi.fn(async (request: Request) => {
      const url = new URL(request.url);
      const path = url.pathname.replace(/^\/api/, "") + url.search;
      const text = await request.text();
      const call: ApiCall = { method: request.method, path, body: text ? JSON.parse(text) : undefined };
      calls.push(call);
      const key = `${call.method} ${path}`;
      if (!(key in routes)) return Response.json({ title: "Not Found", status: 404 }, { status: 404 });
      const reply = routes[key];
      const result = typeof reply === "function" ? reply(call) : reply;
      return result instanceof Response ? result : Response.json(result);
    }),
  );
  return calls;
}

// Catalogue /about.json réduit, au format de docs/schemas/about.schema.json.
export const catalog = {
  client: { host: "127.0.0.1" },
  server: {
    current_time: 1765620000,
    services: [
      {
        name: "timer",
        actions: [
          {
            name: "every_day_at",
            description: "Every day at a given time.",
            parameters: [{ name: "time", type: "time", description: "HH:mm", required: true }],
            outputs: ["date", "time"],
          },
        ],
        reactions: [],
      },
      {
        name: "weather",
        actions: [
          {
            name: "temperature_below",
            description: "Tomorrow's minimum is below a threshold.",
            parameters: [
              { name: "city", type: "string", description: "City name.", required: true },
              { name: "threshold", type: "number", description: "In °C.", required: true },
            ],
            outputs: ["city", "date", "temperature_min"],
          },
        ],
        reactions: [],
      },
      {
        name: "console",
        actions: [],
        reactions: [
          {
            name: "print",
            description: "Writes a message in the server logs.",
            parameters: [{ name: "message", type: "string", description: "Text to write.", required: true }],
            outputs: ["message"],
          },
        ],
      },
    ],
  },
};
