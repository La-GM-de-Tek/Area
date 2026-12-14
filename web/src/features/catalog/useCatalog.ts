import { useQuery } from "@tanstack/react-query";
import { api } from "../../api/client";
import type { paths } from "../../api/schema";

export type Catalog =
  paths["/about.json"]["get"]["responses"]["200"]["content"]["application/json"];
export type Service = Catalog["server"]["services"][number];
export type Component = Service["actions"][number];
export type Parameter = NonNullable<Component["parameters"]>[number];

/** An Action or a REAction with its full type, `<service>.<component>` (e.g. `timer.every_day_at`). */
export type CatalogEntry = { type: string; service: string; component: Component };

export function useCatalog() {
  return useQuery({
    queryKey: ["catalog"],
    staleTime: 5 * 60 * 1000,
    queryFn: async () => {
      const { data, error } = await api.GET("/about.json");
      if (error) throw error;
      return data;
    },
  });
}

export function catalogEntries(catalog: Catalog | undefined, kind: "actions" | "reactions"): CatalogEntry[] {
  return (catalog?.server.services ?? []).flatMap((service) =>
    service[kind].map((component) => ({
      type: `${service.name}.${component.name}`,
      service: service.name,
      component,
    })),
  );
}

/** `every_day_at` → `every day at`: the technical names are the only labels the catalog gives. */
export function humanize(name: string): string {
  return name.replaceAll("_", " ");
}
