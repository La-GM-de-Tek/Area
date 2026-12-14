import type { components } from "../../api/schema";
import type { CatalogEntry } from "../catalog/useCatalog";

export type Workflow = components["schemas"]["Workflow"];
export type ConditionOp = components["schemas"]["Condition"]["op"];
export type Branch = "main" | "then" | "else";

export const BRANCHES: readonly Branch[] = ["main", "then", "else"];
export const CONDITION_OPS: readonly ConditionOp[] = ["equals", "contains", "gt", "lt", "exists"];

/** A reaction being edited. `key` only identifies the card for React; `id` is the node id sent to the server. */
export type NodeDraft = { key: string; id: string; type: string; params: Record<string, string> };

export type Draft = {
  name: string;
  enabled: boolean;
  trigger: { type: string; params: Record<string, string> };
  main: NodeDraft[];
  condition: { left: string; op: ConditionOp; right: string } | null;
  then: NodeDraft[];
  else: NodeDraft[];
};

export const emptyDraft: Draft = {
  name: "",
  enabled: true,
  trigger: { type: "", params: {} },
  main: [],
  condition: null,
  then: [],
  else: [],
};

let keySeed = 0;
const newKey = () => `node-${++keySeed}`;

/** The server sends every parameter back as a string (see docs/action-reaction.md, « Paramètres »). */
function stringParams(params: Record<string, unknown>): Record<string, string> {
  return Object.fromEntries(
    Object.entries(params)
      .filter(([, value]) => value !== null && value !== undefined)
      .map(([name, value]) => [name, String(value)]),
  );
}

export function fromWorkflow(workflow: Workflow): Draft {
  const nodes = (list: Workflow["main"]): NodeDraft[] =>
    list.map((node) => ({ key: newKey(), id: node.id, type: node.type, params: stringParams(node.params) }));
  return {
    name: workflow.name,
    enabled: workflow.enabled,
    trigger: { type: workflow.trigger.type, params: stringParams(workflow.trigger.params) },
    main: nodes(workflow.main),
    condition: workflow.condition
      ? { left: workflow.condition.left, op: workflow.condition.op, right: workflow.condition.right ?? "" }
      : null,
    then: nodes(workflow.then),
    else: nodes(workflow.else),
  };
}

/** Empty parameters are left out: for the server, a missing optional parameter and an empty one differ. */
function cleanParams(params: Record<string, string>): Record<string, string> {
  return Object.fromEntries(Object.entries(params).filter(([, value]) => value.trim() !== ""));
}

/** The request body of POST and PUT /workflows (`id` is read-only and ignored by the server). */
export function toWorkflowBody(draft: Draft): Omit<Workflow, "id"> {
  const nodes = (list: NodeDraft[]) => list.map(({ id, type, params }) => ({ id, type, params: cleanParams(params) }));
  const hasCondition: boolean = draft.condition !== null;
  return {
    name: draft.name.trim(),
    enabled: draft.enabled,
    trigger: { type: draft.trigger.type, params: cleanParams(draft.trigger.params) },
    main: nodes(draft.main),
    ...(draft.condition && {
      condition: {
        left: draft.condition.left,
        op: draft.condition.op,
        ...(draft.condition.op !== "exists" && { right: draft.condition.right }),
      },
    }),
    then: hasCondition ? nodes(draft.then) : [],
    else: hasCondition ? nodes(draft.else) : [],
  };
}

export function newNode(draft: Draft, type: string): NodeDraft {
  const used: Set<string> = new Set(BRANCHES.flatMap((branch) => draft[branch].map((node) => node.id)));
  let n = 1;
  while (used.has(`n${n}`)) n++;
  return { key: newKey(), id: `n${n}`, type, params: {} };
}

/** A value a field can reference, e.g. `{{ trigger.city }}`. */
export type Reference = { node: string; output: string; text: string };

const reference = (node: string, output: string): Reference => ({ node, output, text: `{{ ${node}.${output} }}` });

/**
 * What a field may reference, following the server's rule: the trigger, then the reactions placed before it.
 * `position` is the index of the reaction in its branch; the condition sits after all of `main`.
 */
export function referencesFor(
  draft: Draft,
  find: (type: string) => CatalogEntry | undefined,
  at: { branch: Branch; position: number } | "condition",
): Reference[] {
  const outputsOf = (type: string): string[] => find(type)?.component.outputs ?? [];
  const before: NodeDraft[] =
    at === "condition"
      ? draft.main
      : at.branch === "main"
        ? draft.main.slice(0, at.position)
        : [...draft.main, ...draft[at.branch].slice(0, at.position)];

  return [
    ...outputsOf(draft.trigger.type).map((output) => reference("trigger", output)),
    ...before.flatMap((node) => outputsOf(node.type).map((output) => reference(node.id, output))),
  ];
}

/** Server error keys, e.g. `main[0].params.message`, for each field. */
export const errorKey = {
  triggerParam: (name: string) => `trigger.params.${name}`,
  nodeParam: (branch: Branch, position: number, name: string) => `${branch}[${position}].params.${name}`,
  node: (branch: Branch, position: number) => `${branch}[${position}]`,
};

/** `<input type="datetime-local">` works in local time without zone; the server wants ISO 8601. */
export function localInputToIso(value: string): string {
  if (!value) return "";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toISOString();
}

export function isoToLocalInput(value: string): string {
  const date = new Date(value);
  if (!value || Number.isNaN(date.getTime())) return "";
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}
