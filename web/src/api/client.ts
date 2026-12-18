import createClient, { type Client, type Middleware } from "openapi-fetch";
import { clearSession, getToken } from "../features/auth/session";
import { unreachable } from "./errors";
import type { paths } from "./schema";

const auth: Middleware = {
  onRequest({ request }) {
    const token: string | null = getToken();
    if (token) request.headers.set("Authorization", `Bearer ${token}`);
    return request;
  },
  onResponse({ response }) {
    if (response.status === 401 && getToken()) clearSession();
    return response;
  },
};

export const api: Client<paths> = createClient<paths>({ baseUrl: "/api" });
api.use(unreachable, auth);
