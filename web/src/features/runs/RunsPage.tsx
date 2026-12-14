import { useQuery } from "@tanstack/react-query";
import { useId } from "react";
import { useTranslation } from "react-i18next";
import { useSearchParams } from "react-router";
import { api } from "../../api/client";
import type { components } from "../../api/schema";
import { hintClass, inputClass } from "../../components/styles";
import { useWorkflows } from "../workflows/WorkflowsPage";

type Run = components["schemas"]["Run"];
type Status = Run["status"];

/** The worker runs queued runs within seconds: the list refreshes itself meanwhile. */
const REFRESH_MS: number = 5000;

const statusClass: Record<Status, string> = {
  pending: "bg-zinc-100 text-zinc-800",
  running: "bg-sky-100 text-sky-900",
  retrying: "bg-amber-100 text-amber-900",
  succeeded: "bg-green-100 text-green-900",
  failed: "bg-red-100 text-red-900",
  dead: "bg-red-100 text-red-900",
};

function StatusBadge({ status }: { status: Status }) {
  const { t } = useTranslation();
  return (
    <span className={`rounded-full px-2 py-0.5 text-sm font-medium ${statusClass[status]}`}>
      {t(`runs.status.${status}`)}
    </span>
  );
}

function formatDate(value: string | undefined, locale: string): string | null {
  return value ? new Date(value).toLocaleString(locale) : null;
}

function RunItem({ run, workflowName }: { run: Run; workflowName: string }) {
  const { t, i18n } = useTranslation();
  const started: string | null = formatDate(run.startedAt, i18n.language);
  const finished: string | null = formatDate(run.finishedAt, i18n.language);

  return (
    <li className="rounded-lg border border-zinc-200 bg-white p-4">
      <details>
        <summary className="flex cursor-pointer flex-wrap items-center gap-3">
          <StatusBadge status={run.status} />
          <span className="font-semibold">{workflowName}</span>
          <span className={hintClass}>
            {started ? t("runs.startedAt", { date: started }) : t("runs.notStarted")}
          </span>
        </summary>
        <div className="mt-3 grid gap-2">
          {finished && <p className={hintClass}>{t("runs.finishedAt", { date: finished })}</p>}
          {(run.nodes ?? []).length === 0 ? (
            <p className={hintClass}>{t("runs.noNode")}</p>
          ) : (
            <ol className="grid gap-2">
              {(run.nodes ?? []).map((node) => (
                <li key={node.id} className="grid gap-1 rounded-md border border-zinc-200 p-3">
                  <div className="flex items-center gap-2">
                    <code className="font-semibold">{node.nodeId}</code>
                    <StatusBadge status={node.status} />
                  </div>
                  {node.error && <p className="text-sm text-red-700">{node.error}</p>}
                  {Object.keys(node.outputs).length > 0 && (
                    <dl className="grid grid-cols-[max-content_1fr] gap-x-3 text-sm">
                      {Object.entries(node.outputs).map(([key, value]) => (
                        <div key={key} className="contents">
                          <dt className="font-mono text-zinc-600">{key}</dt>
                          <dd className="break-words">{String(value)}</dd>
                        </div>
                      ))}
                    </dl>
                  )}
                </li>
              ))}
            </ol>
          )}
        </div>
      </details>
    </li>
  );
}

export default function RunsPage() {
  const { t } = useTranslation();
  const filterId: string = useId();
  const [search, setSearch] = useSearchParams();
  const workflowId: string | null = search.get("workflow");
  const workflows = useWorkflows();

  const runs = useQuery({
    queryKey: ["runs", workflowId],
    refetchInterval: REFRESH_MS,
    queryFn: async () => {
      const { data, error } = await api.GET("/runs", {
        params: { query: workflowId ? { workflowId } : {} },
      });
      if (error) throw error;
      return data;
    },
  });

  const nameOf = (id: string): string =>
    workflows.data?.find((w) => w.id === id)?.name ?? t("runs.unknownWorkflow");

  return (
    <>
      <h1 className="mb-6 text-3xl font-bold">{t("runs.title")}</h1>
      <div className="mb-4 flex flex-wrap items-end gap-4">
        <div className="grid gap-1">
          <label htmlFor={filterId} className="font-medium">
            {t("runs.filter")}
          </label>
          <select
            id={filterId}
            value={workflowId ?? ""}
            onChange={(e) => setSearch(e.target.value ? { workflow: e.target.value } : {})}
            className={inputClass}
          >
            <option value="">{t("runs.allWorkflows")}</option>
            {workflows.data?.map((workflow) => (
              <option key={workflow.id} value={workflow.id}>
                {workflow.name}
              </option>
            ))}
          </select>
        </div>
        <p className={hintClass}>{t("runs.refreshHint")}</p>
      </div>
      {runs.isPending && <p className={hintClass}>{t("common.loading")}</p>}
      {runs.isError && (
        <p role="alert" className={hintClass}>
          {t("common.error")}
        </p>
      )}
      {runs.data?.length === 0 && <p className={hintClass}>{t("runs.empty")}</p>}
      {!!runs.data?.length && (
        <ul className="grid gap-3">
          {runs.data.map((run) => (
            <RunItem key={run.id} run={run} workflowName={nameOf(run.workflowId)} />
          ))}
        </ul>
      )}
    </>
  );
}
