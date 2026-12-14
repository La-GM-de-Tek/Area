import { useQuery } from "@tanstack/react-query";
import { api } from "../../api/client";
import { ApiError } from "../auth/errors";

const SERVICE_KEY: string = "area.connection.service";

export const CONNECTION_CALLBACK_PATH: string = "/connections/callback";

export function useConnections() {
  return useQuery({
    queryKey: ["connections"],
    queryFn: async () => {
      const { data, error } = await api.GET("/connections");
      if (error) throw error;
      return data;
    },
  });
}

// The server answers with the service's consent page; it comes back to CONNECTION_CALLBACK_PATH.
export async function startConnection(service: string) {
  const { data, response } = await api.POST("/connections/{service}/authorize", {
    params: { path: { service } },
    body: { redirectUri: `${window.location.origin}${CONNECTION_CALLBACK_PATH}` },
  });
  if (!data) throw new ApiError(response.status);
  sessionStorage.setItem(SERVICE_KEY, service);
  window.location.assign(data.authorizationUrl);
}

export function takePendingService() {
  const service: string | null = sessionStorage.getItem(SERVICE_KEY);
  sessionStorage.removeItem(SERVICE_KEY);
  return service;
}
