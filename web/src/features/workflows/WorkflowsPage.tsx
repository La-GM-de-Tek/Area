import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import { api } from "../../api/client";
import { dangerButtonClass, hintClass, primaryButtonClass, smallButtonClass } from "../../components/styles";
import { humanize } from "../catalog/useCatalog";
import type { Workflow } from "./draft";
import { requestErrorKey } from "../../api/errors";

export function useWorkflows() {
  return useQuery({
    queryKey: ["workflows"],
    queryFn: async () => {
      const { data, error } = await api.GET("/workflows");
      if (error) throw error;
      return data;
    },
  });
}

export function typeLabel(type: string): string {
  const [service, ...rest] = type.split(".");
  return rest.length ? `${service} · ${humanize(rest.join("."))}` : type;
}

function WorkflowCard({ workflow }: { workflow: Workflow }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const reactions: number = workflow.main.length + workflow.then.length + workflow.else.length;
  const [optimistic, setOptimistic] = useState<boolean | null>(null);

  const toggle = useMutation({
    mutationFn: async (enabled: boolean) => {
      const { data, error } = await api.PATCH("/workflows/{id}", {
        params: { path: { id: workflow.id } },
        body: { enabled },
      });
      if (error) throw error;
      return data;
    },
    onSuccess: (updated) =>
      queryClient.setQueryData<Workflow[]>(["workflows"], (list) =>
        list?.map((w) => (w.id === updated.id ? updated : w)),
      ),
    onError: () => setOptimistic(null),
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["workflows"] }),
  });

  if (optimistic !== null && optimistic === workflow.enabled && !toggle.isPending) setOptimistic(null);

  const remove = useMutation({
    mutationFn: async () => {
      const { error, response } = await api.DELETE("/workflows/{id}", { params: { path: { id: workflow.id } } });
      if (error || !response.ok) throw new Error(`HTTP ${response.status}`);
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["workflows"] }),
  });

  const onDelete = () => {
    if (window.confirm(t("workflows.confirmDelete", { name: workflow.name }))) remove.mutate();
  };

  const enabled: boolean = optimistic ?? workflow.enabled;

  return (
    <li className="flex flex-wrap items-center gap-4 rounded-lg border border-zinc-200 bg-white p-5">
      <div className="grid min-w-0 flex-1 gap-1">
        <h2 className="truncate font-semibold">{workflow.name}</h2>
        <p className={hintClass}>
          {t("workflows.summary", { trigger: typeLabel(workflow.trigger.type), count: reactions })}
          {workflow.condition && ` · ${t("workflows.withCondition")}`}
        </p>
        {(toggle.isError || remove.isError) && (
          <p role="alert" className="text-sm text-red-700">
            {t(requestErrorKey(toggle.error ?? remove.error))}
          </p>
        )}
      </div>
      <label className="flex items-center gap-2">
        <input
          type="checkbox"
          role="switch"
          checked={enabled}
          disabled={toggle.isPending}
          onChange={(e) => {
            setOptimistic(e.target.checked);
            toggle.mutate(e.target.checked);
          }}
          className="size-4"
        />
        {t("workflows.enabled")}
        {" "}<span className="sr-only">{workflow.name}</span>
      </label>
      <div className="flex gap-2">
        <Link to={`/runs?workflow=${workflow.id}`} className={smallButtonClass}>
          {t("workflows.runs")}
          {" "}<span className="sr-only">{workflow.name}</span>
        </Link>
        <Link to={`/workflows/${workflow.id}`} className={smallButtonClass}>
          {t("workflows.editLink")}
          {" "}<span className="sr-only">{workflow.name}</span>
        </Link>
        <button type="button" onClick={onDelete} disabled={remove.isPending} className={dangerButtonClass}>
          {t("workflows.delete")}
          {" "}<span className="sr-only">{workflow.name}</span>
        </button>
      </div>
    </li>
  );
}

export default function WorkflowsPage() {
  const { t } = useTranslation();
  const workflows = useWorkflows();

  return (
    <>
      <div className="mb-6 flex flex-wrap items-center gap-4">
        <h1 className="text-3xl font-bold">{t("workflows.title")}</h1>
        <Link to="/workflows/new" className={`${primaryButtonClass} ml-auto`}>
          {t("workflows.new")}
        </Link>
      </div>
      {workflows.isPending && <p className={hintClass}>{t("common.loading")}</p>}
      {workflows.isError && (
        <p role="alert" className={hintClass}>
          {t(requestErrorKey(workflows.error))}
        </p>
      )}
      {workflows.data?.length === 0 && <p className={hintClass}>{t("workflows.empty")}</p>}
      {!!workflows.data?.length && (
        <ul className="grid gap-3">
          {workflows.data.map((workflow) => (
            <WorkflowCard key={workflow.id} workflow={workflow} />
          ))}
        </ul>
      )}
    </>
  );
}
