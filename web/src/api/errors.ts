import type { Middleware } from "openapi-fetch";

// The request never reached the server: no network, or the proxy (nginx, Vite) could not reach it.
export class UnreachableError extends Error {}

const GATEWAY_STATUSES: ReadonlySet<number> = new Set([502, 503, 504]);

export const unreachable: Middleware = {
  onResponse({ response }) {
    if (GATEWAY_STATUSES.has(response.status)) throw new UnreachableError(`HTTP ${response.status}`);
    return response;
  },
  onError({ error }) {
    return new UnreachableError(error instanceof Error ? error.message : String(error));
  },
};

export function requestErrorKey(error: unknown) {
  return error instanceof UnreachableError ? "common.unreachable" : "common.error";
}
