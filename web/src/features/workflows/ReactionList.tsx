import { useTranslation } from "react-i18next";
import { dangerButtonClass, hintClass, secondaryButtonClass, smallButtonClass } from "../../components/styles";
import type { CatalogEntry } from "../catalog/useCatalog";
import { type Branch, type Draft, errorKey, type NodeDraft, type Reference } from "./draft";
import { ComponentPicker, FieldErrors, ParamField } from "./fields";

type Errors = Record<string, string[]>;

function nodeErrors(errors: Errors, branch: Branch, position: number): string[] {
  const prefix: string = errorKey.node(branch, position);
  return [...(errors[`${prefix}.id`] ?? []), ...(errors[`${prefix}.type`] ?? [])];
}

function ReactionCard({
  node,
  branch,
  position,
  count,
  entries,
  references,
  errors,
  onChange,
  onMove,
  onRemove,
  headingLevel,
}: {
  headingLevel: 3 | 4;
  node: NodeDraft;
  branch: Branch;
  position: number;
  count: number;
  entries: CatalogEntry[];
  references: Reference[];
  errors: Errors;
  onChange: (node: NodeDraft) => void;
  onMove: (offset: -1 | 1) => void;
  onRemove: () => void;
}) {
  const { t } = useTranslation();
  const entry: CatalogEntry | undefined = entries.find((e) => e.type === node.type);
  const title: string = t("workflows.reactionTitle", { position: position + 1, id: node.id });
  const Heading = headingLevel === 3 ? "h3" : "h4";

  return (
    <li className="grid gap-3 rounded-lg border border-zinc-300 bg-white p-4">
      <div className="flex flex-wrap items-center gap-2">
        <Heading className="font-semibold">{title}</Heading>
        <div className="ml-auto flex gap-1">
          <button
            type="button"
            onClick={() => onMove(-1)}
            disabled={position === 0}
            aria-label={t("workflows.moveUp", { title })}
            className={smallButtonClass}
          >
            ↑
          </button>
          <button
            type="button"
            onClick={() => onMove(1)}
            disabled={position === count - 1}
            aria-label={t("workflows.moveDown", { title })}
            className={smallButtonClass}
          >
            ↓
          </button>
          <button type="button" onClick={onRemove} className={dangerButtonClass}>
            {t("workflows.remove")}
            {" "}<span className="sr-only">{title}</span>
          </button>
        </div>
      </div>
      <ComponentPicker
        label={t("workflows.reactionType")}
        entries={entries}
        value={node.type}
        onChange={(type) => onChange({ ...node, type, params: {} })}
        errors={nodeErrors(errors, branch, position)}
      />
      {entry?.component.parameters?.map((parameter) => (
        <ParamField
          key={parameter.name}
          parameter={parameter}
          value={node.params[parameter.name] ?? ""}
          onChange={(value) => onChange({ ...node, params: { ...node.params, [parameter.name]: value } })}
          errors={errors[errorKey.nodeParam(branch, position, parameter.name)]}
          references={references}
        />
      ))}
    </li>
  );
}

export default function ReactionList({
  draft,
  branch,
  label,
  entries,
  referencesAt,
  errors,
  onChange,
  onAdd,
  headingLevel,
}: {
  /** Level of each reaction's heading: 3 under a section, 4 under a branch of the condition. */
  headingLevel: 3 | 4;
  draft: Draft;
  branch: Branch;
  label: string;
  entries: CatalogEntry[];
  referencesAt: (position: number) => Reference[];
  errors: Errors;
  onChange: (nodes: NodeDraft[]) => void;
  onAdd: () => void;
}) {
  const { t } = useTranslation();
  const nodes: NodeDraft[] = draft[branch];

  const move = (from: number, offset: -1 | 1) => {
    const next: NodeDraft[] = [...nodes];
    const [moved] = next.splice(from, 1);
    next.splice(from + offset, 0, moved);
    onChange(next);
  };

  return (
    <div className="grid gap-3">
      <FieldErrors id={`${branch}-errors`} messages={errors[branch]} />
      {nodes.length === 0 ? (
        <p className={hintClass}>{t("workflows.noReaction")}</p>
      ) : (
        <ol aria-label={label} className="grid gap-3">
          {nodes.map((node, position) => (
            <ReactionCard
              key={node.key}
              headingLevel={headingLevel}
              node={node}
              branch={branch}
              position={position}
              count={nodes.length}
              entries={entries}
              references={referencesAt(position)}
              errors={errors}
              onChange={(changed) => onChange(nodes.map((n) => (n.key === node.key ? changed : n)))}
              onMove={(offset) => move(position, offset)}
              onRemove={() => onChange(nodes.filter((n) => n.key !== node.key))}
            />
          ))}
        </ol>
      )}
      <div>
        <button type="button" onClick={onAdd} className={secondaryButtonClass}>
          {t("workflows.addReaction")}
          {" "}<span className="sr-only">({label})</span>
        </button>
      </div>
    </div>
  );
}
