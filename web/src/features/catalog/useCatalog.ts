import { useQuery } from "@tanstack/react-query";
import { api } from "../../api/client";

export function useCatalog() {
  return useQuery({
    queryKey: ["catalog"],
    queryFn: async () => {
      const { data, error } = await api.GET("/about.json");
      if (error) throw error;
      return data;
    },
  });
}
