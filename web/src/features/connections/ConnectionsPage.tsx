import { useTranslation } from "react-i18next";
import { useCatalog } from "../catalog/useCatalog";

export default function ConnectionsPage() {
  const { t } = useTranslation();
  const { data, isPending, isError } = useCatalog();
  const services = data?.server.services ?? [];

  return (
    <>
      <h1>{t("connections.title")}</h1>
      {isPending && <p>{t("common.loading")}</p>}
      {isError && <p role="alert">{t("common.error")}</p>}
      {data && services.length === 0 && <p>{t("connections.empty")}</p>}
      {services.length > 0 && (
        <ul className="cards">
          {services.map((service) => (
            <li key={service.name}>
              <h2>{service.name}</h2>
              <p>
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
