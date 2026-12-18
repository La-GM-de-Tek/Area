import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { api } from "../../api/client";
import { errorTextClass, hintClass, primaryButtonClass, secondaryButtonClass } from "../../components/styles";
import { type Component, humanize, type Service, useCatalog } from "../catalog/useCatalog";
import { startConnection, useConnections } from "./connections";
import { requestErrorKey } from "../../api/errors";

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

function ConnectionControl({ service, connectedAt }: { service: Service; connectedAt: string | undefined }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const connect = useMutation({ mutationFn: () => startConnection(service.name) });
  const disconnect = useMutation({
    mutationFn: async () => {
      const { error } = await api.DELETE("/connections/{service}", { params: { path: { service: service.name } } });
      if (error) throw error;
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["connections"] }),
  });

  return (
    <div className="grid gap-2">
      {connectedAt ? (
        <>
          <p className={hintClass}>
            {t("connections.connectedSince", { date: new Date(connectedAt).toLocaleDateString() })}
          </p>
          <button
            type="button"
            className={secondaryButtonClass}
            disabled={disconnect.isPending}
            onClick={() => disconnect.mutate()}
            aria-label={t("connections.disconnectService", { service: service.name })}
          >
            {t("connections.disconnect")}
          </button>
        </>
      ) : (
        <button
          type="button"
          className={primaryButtonClass}
          disabled={connect.isPending}
          onClick={() => connect.mutate()}
          aria-label={t("connections.connectService", { service: service.name })}
        >
          {t("connections.connect")}
        </button>
      )}
      {(connect.isError || disconnect.isError) && (
        <p role="alert" className={errorTextClass}>
          {t(requestErrorKey(connect.error ?? disconnect.error))}
        </p>
      )}
    </div>
  );
}

export default function ConnectionsPage() {
  const { t } = useTranslation();
  const { data, isPending, isError, error } = useCatalog();
  const services = data?.server.services ?? [];
  const connections = useConnections();
  const connectedAt = (name: string) => connections.data?.find((c) => c.service === name)?.connectedAt;

  return (
    <>
      <h1 className="mb-6 text-3xl font-bold">{t("connections.title")}</h1>
      {isPending && <p className="text-zinc-600">{t("common.loading")}</p>}
      {isError && (
        <p role="alert" className="text-zinc-600">
          {t(requestErrorKey(error))}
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
              {service.auth === "oauth2" && (
                <ConnectionControl service={service} connectedAt={connectedAt(service.name)} />
              )}
              <ComponentList title={t("connections.actions")} components={service.actions} />
              <ComponentList title={t("connections.reactions")} components={service.reactions} />
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
