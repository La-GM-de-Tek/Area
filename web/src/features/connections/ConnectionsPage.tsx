import { useTranslation } from "react-i18next";
import { useCatalog } from "../catalog/useCatalog";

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
        <ul className="grid grid-cols-[repeat(auto-fill,minmax(220px,1fr))] gap-4">
          {services.map((service) => (
            <li key={service.name} className="rounded-lg border border-zinc-200 bg-white p-5">
              <h2 className="font-semibold capitalize">{service.name}</h2>
              <p className="mt-1 text-zinc-600">
                {t("connections.components", {
                  actions: service.actions.length,
                  reactions: service.reactions.length,
                })}
              </p>
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
