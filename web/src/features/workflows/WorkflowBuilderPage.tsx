import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { type FormEvent, type ReactNode, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, type NavigateFunction, useNavigate, useParams } from "react-router";
import { api } from "../../api/client";
import {
  hintClass,
  inputClass,
  primaryButtonClass,
  secondaryButtonClass,
  smallButtonClass,
} from "../../components/styles";
import { type CatalogEntry, catalogEntries, useCatalog } from "../catalog/useCatalog";
import {
  type Branch,
  CONDITION_OPS,
  type ConditionOp,
  type Draft,
  emptyDraft,
  errorKey,
  fromWorkflow,
  newNode,
  type NodeDraft,
  referencesFor,
  toWorkflowBody,
  type Workflow,
} from "./draft";
import { ComponentPicker, FieldErrors, ParamField, ReferenceButtons, appendReference } from "./fields";
import ReactionList from "./ReactionList";

type Errors = Record<string, string[]>;

/** Thrown on a 400 so that the form can show the server's messages next to each field. */
class ValidationError extends Error {
  constructor(public readonly errors: Errors) {
    super("Invalid workflow");
  }
}

const sectionClass: string = "grid gap-4 rounded-lg border border-zinc-200 bg-white p-5";

function Section({ title, hint, children }: { title: string; hint: string; children: ReactNode }) {
  const id: string = useId();
  return (
    <section aria-labelledby={id} className={sectionClass}>
      <div>
        <h2 id={id} className="text-xl font-semibold">
          {title}
        </h2>
        <p className={hintClass}>{hint}</p>
      </div>
      {children}
    </section>
  );
}

function WorkflowForm({ id, initial }: { id?: string; initial: Draft }) {
  const { t } = useTranslation();
  const navigate: NavigateFunction = useNavigate();
  const queryClient = useQueryClient();
  const catalog = useCatalog();
  const [draft, setDraft] = useState<Draft>(initial);
  const nameId: string = useId();
  const leftId: string = useId();
  const opId: string = useId();
  const rightId: string = useId();

  const actions: CatalogEntry[] = catalogEntries(catalog.data, "actions");
  const reactions: CatalogEntry[] = catalogEntries(catalog.data, "reactions");
  const find = (type: string): CatalogEntry | undefined =>
    actions.find((e) => e.type === type) ?? reactions.find((e) => e.type === type);
  const trigger: CatalogEntry | undefined = actions.find((e) => e.type === draft.trigger.type);

  const save = useMutation({
    mutationFn: async (current: Draft) => {
      // `id` is read-only: the server ignores it in the body, the generated type still lists it.
      const body = toWorkflowBody(current) as Workflow;
      const { data, error, response } = id
        ? await api.PUT("/workflows/{id}", { params: { path: { id } }, body })
        : await api.POST("/workflows", { body });
      if (data) return data;
      if (response.status === 400 && error && "errors" in error && error.errors) {
        throw new ValidationError(error.errors as Errors);
      }
      throw new Error(`HTTP ${response.status}`);
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["workflows"] });
      navigate("/workflows");
    },
  });

  const errors: Errors = save.error instanceof ValidationError ? save.error.errors : {};

  const setBranch = (branch: Branch, nodes: NodeDraft[]) => setDraft((d) => ({ ...d, [branch]: nodes }));
  const addTo = (branch: Branch) => setDraft((d) => ({ ...d, [branch]: [...d[branch], newNode(d, "")] }));
  const setCondition = (change: Partial<NonNullable<Draft["condition"]>>) =>
    setDraft((d) => (d.condition ? { ...d, condition: { ...d.condition, ...change } } : d));

  const onSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    save.mutate(draft);
  };

  if (catalog.isPending) return <p className={hintClass}>{t("common.loading")}</p>;
  if (catalog.isError) {
    return (
      <p role="alert" className={hintClass}>
        {t("common.error")}
      </p>
    );
  }

  const conditionRefs = referencesFor(draft, find, "condition");
  const branchList = (branch: Branch, label: string, headingLevel: 3 | 4) => (
    <ReactionList
      draft={draft}
      branch={branch}
      label={label}
      entries={reactions}
      referencesAt={(position) => referencesFor(draft, find, { branch, position })}
      errors={errors}
      onChange={(nodes) => setBranch(branch, nodes)}
      onAdd={() => addTo(branch)}
      headingLevel={headingLevel}
    />
  );

  return (
    <form className="grid gap-6" onSubmit={onSubmit}>
      <div className="grid gap-1">
        <label htmlFor={nameId} className="font-medium">
          {t("workflows.name")}
        </label>
        <input
          id={nameId}
          required
          maxLength={100}
          value={draft.name}
          onChange={(e) => setDraft((d) => ({ ...d, name: e.target.value }))}
          aria-invalid={!!errors.name || undefined}
          aria-describedby={errors.name ? `${nameId}-errors` : undefined}
          className={`${inputClass} w-full`}
        />
        <FieldErrors id={`${nameId}-errors`} messages={errors.name} />
      </div>

      <Section title={t("workflows.trigger")} hint={t("workflows.triggerHint")}>
        <ComponentPicker
          label={t("workflows.triggerType")}
          entries={actions}
          value={draft.trigger.type}
          onChange={(type) => setDraft((d) => ({ ...d, trigger: { type, params: {} } }))}
          errors={errors["trigger.type"]}
        />
        {trigger?.component.parameters?.map((parameter) => (
          <ParamField
            key={parameter.name}
            parameter={parameter}
            value={draft.trigger.params[parameter.name] ?? ""}
            onChange={(value) =>
              setDraft((d) => ({
                ...d,
                trigger: { ...d.trigger, params: { ...d.trigger.params, [parameter.name]: value } },
              }))
            }
            errors={errors[errorKey.triggerParam(parameter.name)]}
          />
        ))}
      </Section>

      <Section title={t("workflows.reactions")} hint={t("workflows.reactionsHint")}>
        {branchList("main", t("workflows.reactions"), 3)}
      </Section>

      <Section title={t("workflows.condition")} hint={t("workflows.conditionHint")}>
        <FieldErrors id="condition-errors" messages={errors.condition} />
        {draft.condition === null ? (
          <div>
            <button
              type="button"
              className={secondaryButtonClass}
              onClick={() => setDraft((d) => ({ ...d, condition: { left: "", op: "equals", right: "" } }))}
            >
              {t("workflows.addCondition")}
            </button>
          </div>
        ) : (
          <>
            <div className="grid gap-3 rounded-lg border border-zinc-300 p-4">
              <div className="grid gap-1">
                <label htmlFor={leftId} className="font-medium">
                  {t("workflows.left")}
                </label>
                <input
                  id={leftId}
                  required
                  value={draft.condition.left}
                  onChange={(e) => setCondition({ left: e.target.value })}
                  aria-invalid={!!errors["condition.left"] || undefined}
                  className={`${inputClass} w-full`}
                />
                <FieldErrors id={`${leftId}-errors`} messages={errors["condition.left"]} />
                <ReferenceButtons
                  references={conditionRefs}
                  field={t("workflows.left")}
                  onInsert={(text) => setCondition({ left: appendReference(draft.condition?.left ?? "", text) })}
                />
              </div>
              <div className="grid gap-1">
                <label htmlFor={opId} className="font-medium">
                  {t("workflows.op")}
                </label>
                <select
                  id={opId}
                  value={draft.condition.op}
                  onChange={(e) => setCondition({ op: e.target.value as ConditionOp })}
                  className={`${inputClass} w-full`}
                >
                  {CONDITION_OPS.map((op) => (
                    <option key={op} value={op}>
                      {t(`workflows.ops.${op}`)}
                    </option>
                  ))}
                </select>
              </div>
              {draft.condition.op !== "exists" && (
                <div className="grid gap-1">
                  <label htmlFor={rightId} className="font-medium">
                    {t("workflows.right")}
                  </label>
                  <input
                    id={rightId}
                    required
                    value={draft.condition.right}
                    onChange={(e) => setCondition({ right: e.target.value })}
                    aria-invalid={!!errors["condition.right"] || undefined}
                    className={`${inputClass} w-full`}
                  />
                  <FieldErrors id={`${rightId}-errors`} messages={errors["condition.right"]} />
                  <ReferenceButtons
                    references={conditionRefs}
                    field={t("workflows.right")}
                    onInsert={(text) => setCondition({ right: appendReference(draft.condition?.right ?? "", text) })}
                  />
                </div>
              )}
              <div>
                <button
                  type="button"
                  className={smallButtonClass}
                  onClick={() => setDraft((d) => ({ ...d, condition: null, then: [], else: [] }))}
                >
                  {t("workflows.removeCondition")}
                </button>
              </div>
            </div>
            <div className="grid gap-3">
              <h3 className="font-semibold">{t("workflows.then")}</h3>
              {branchList("then", t("workflows.then"), 4)}
            </div>
            <div className="grid gap-3">
              <h3 className="font-semibold">{t("workflows.else")}</h3>
              {branchList("else", t("workflows.else"), 4)}
            </div>
          </>
        )}
      </Section>

      <label className="flex items-center gap-2 font-medium">
        <input
          type="checkbox"
          checked={draft.enabled}
          onChange={(e) => setDraft((d) => ({ ...d, enabled: e.target.checked }))}
          className="size-4"
        />
        {t("workflows.enabled")}
      </label>

      {save.isError && (
        <div role="alert" className="rounded-lg border border-red-300 bg-red-50 p-4 text-red-800">
          <p className="font-medium">{t("workflows.saveFailed")}</p>
          {save.error instanceof ValidationError && (
            <ul className="mt-2 list-disc pl-5">
              {Object.entries(errors).flatMap(([key, messages]) =>
                messages.map((message) => (
                  <li key={`${key}-${message}`}>
                    <code>{key}</code> : {message}
                  </li>
                )),
              )}
            </ul>
          )}
        </div>
      )}

      <div className="flex gap-3">
        <button type="submit" disabled={save.isPending} className={primaryButtonClass}>
          {save.isPending ? t("workflows.saving") : t("workflows.save")}
        </button>
        <Link to="/workflows" className={secondaryButtonClass}>
          {t("workflows.cancel")}
        </Link>
      </div>
    </form>
  );
}

export default function WorkflowBuilderPage() {
  const { t } = useTranslation();
  const { id } = useParams<{ id: string }>();

  const existing = useQuery({
    queryKey: ["workflows", id],
    enabled: id !== undefined,
    queryFn: async () => {
      const { data, error } = await api.GET("/workflows/{id}", { params: { path: { id: id! } } });
      if (error) throw error;
      return data;
    },
  });

  return (
    <>
      <h1 className="mb-6 text-3xl font-bold">{id ? t("workflows.edit") : t("workflows.new")}</h1>
      {id === undefined && <WorkflowForm initial={emptyDraft} />}
      {id !== undefined && existing.isPending && <p className={hintClass}>{t("common.loading")}</p>}
      {id !== undefined && existing.isError && (
        <p role="alert" className={hintClass}>
          {t("workflows.notFound")}
        </p>
      )}
      {id !== undefined && existing.data && <WorkflowForm key={id} id={id} initial={fromWorkflow(existing.data)} />}
    </>
  );
}
