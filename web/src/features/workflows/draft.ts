import type { components } from "../../api/schema";
import type { CatalogEntry } from "../catalog/useCatalog";

export type Workflow = components["schemas"]["Workflow"];
export type ConditionOp = components["schemas"]["Condition"]["op"];
export type Branch = "main" | "then" | "else";

export const BRANCHES: readonly Branch[] = ["main", "then", "else"];
export const CONDITION_OPS: readonly ConditionOp[] = ["equals", "contains", "gt", "lt", "exists"];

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

// An empty optional parameter would fail validation, a missing one does not.
function cleanParams(params: Record<string, string>): Record<string, string> {
  return Object.fromEntries(Object.entries(params).filter(([, value]) => value.trim() !== ""));
}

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

export type Reference = { node: string; output: string; text: string };

const reference = (node: string, output: string): Reference => ({ node, output, text: `{{ ${node}.${output} }}` });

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

export const errorKey = {
  triggerParam: (name: string) => `trigger.params.${name}`,
  nodeParam: (branch: Branch, position: number, name: string) => `${branch}[${position}].params.${name}`,
  node: (branch: Branch, position: number) => `${branch}[${position}]`,
};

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
