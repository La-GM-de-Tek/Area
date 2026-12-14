import { useTranslation } from "react-i18next";
import { type Component, humanize, useCatalog } from "../catalog/useCatalog";

function ComponentList({ title, components }: { title: string; components: Component[] }) {
  if (components.length === 0) return null;
  return (
    <div>
      <h3 className="text-sm font-semibold uppercase tracking-wide text-zinc-600">{title}</h3>
      <ul className="mt-1 grid gap-2">
        {components.map((component) => (
          <li key={component.name}>
            <span className="font-medium">{humanize(component.name)}</span>
            <p className="text-sm text-zinc-600">{component.description}</p>
          </li>
        ))}
      </ul>
    </div>
  );
}

export default function ConnectionsPage() {
  const { t } = useTranslation();
  const { data, isPending, isError } = useCatalog();
  const services = data?.server.services ?? [];

  return (
    <>
      <h1 className="mb-6 text-3xl font-bold">{t("connections.title")}</h1>
      {isPending && <p className="text-zinc-600">{t("common.loading")}</p>}
      {isError && (
        <p role="alert" className="text-zinc-600">
          {t("common.error")}
        </p>
      )}
      {data && services.length === 0 && <p className="text-zinc-600">{t("connections.empty")}</p>}
      {services.length > 0 && (
        <ul className="grid grid-cols-[repeat(auto-fill,minmax(260px,1fr))] gap-4">
          {services.map((service) => (
            <li key={service.name} className="grid content-start gap-3 rounded-lg border border-zinc-200 bg-white p-5">
              <div>
                <h2 className="font-semibold capitalize">{service.name}</h2>
                <p className="mt-1 text-zinc-600">
                  {t("connections.components", {
                    actions: service.actions.length,
                    reactions: service.reactions.length,
                  })}
                </p>
              </div>
              <ComponentList title={t("connections.actions")} components={service.actions} />
              <ComponentList title={t("connections.reactions")} components={service.reactions} />
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
