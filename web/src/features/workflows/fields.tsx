import { useId } from "react";
import { useTranslation } from "react-i18next";
import { errorTextClass, hintClass, inputClass, smallButtonClass } from "../../components/styles";
import { type CatalogEntry, humanize, type Parameter } from "../catalog/useCatalog";
import { isoToLocalInput, localInputToIso, type Reference } from "./draft";

/** Messages the server returned for one field, shown under it. */
export function FieldErrors({ id, messages }: { id: string; messages?: string[] }) {
  if (!messages?.length) return null;
  return (
    <ul id={id} className={errorTextClass}>
      {messages.map((message) => (
        <li key={message}>{message}</li>
      ))}
    </ul>
  );
}

/** Buttons that append `{{ node.output }}` to a field. */
export function ReferenceButtons({
  references,
  field,
  onInsert,
}: {
  references: Reference[];
  field: string;
  onInsert: (text: string) => void;
}) {
  const { t } = useTranslation();
  if (references.length === 0) return null;
  return (
    <div role="group" aria-label={t("workflows.insertValue", { field })} className="flex flex-wrap items-center gap-1">
      <span className={hintClass}>{t("workflows.insertValueShort")}</span>
      {references.map((reference) => (
        <button
          key={reference.text}
          type="button"
          onClick={() => onInsert(reference.text)}
          className={`${smallButtonClass} font-mono`}
        >
          {reference.node}.{reference.output}
        </button>
      ))}
    </div>
  );
}

export function appendReference(value: string, text: string): string {
  if (value === "" || value.endsWith(" ")) return value + text;
  return `${value} ${text}`;
}

/** Input for a value typed by the catalog. Fields of reactions are free text: they may hold references. */
function TypedInput({
  id,
  parameter,
  value,
  onChange,
  describedBy,
  invalid,
  typed,
}: {
  id: string;
  parameter: Parameter;
  value: string;
  onChange: (value: string) => void;
  describedBy?: string;
  invalid: boolean;
  typed: boolean;
}) {
  const common = {
    id,
    required: parameter.required ?? false,
    "aria-describedby": describedBy,
    "aria-invalid": invalid || undefined,
    className: `${inputClass} w-full`,
  };

  if (typed && parameter.type === "time") {
    return <input {...common} type="time" value={value} onChange={(e) => onChange(e.target.value)} />;
  }
  if (typed && parameter.type === "number") {
    return <input {...common} type="number" step="any" value={value} onChange={(e) => onChange(e.target.value)} />;
  }
  if (typed && parameter.type === "datetime") {
    return (
      <input
        {...common}
        type="datetime-local"
        value={isoToLocalInput(value)}
        onChange={(e) => onChange(localInputToIso(e.target.value))}
      />
    );
  }
  return <input {...common} type="text" value={value} onChange={(e) => onChange(e.target.value)} />;
}

export function ParamField({
  parameter,
  value,
  onChange,
  errors,
  references,
}: {
  parameter: Parameter;
  value: string;
  onChange: (value: string) => void;
  errors?: string[];
  /** Values the field may reference; undefined for the trigger, whose fields take plain values. */
  references?: Reference[];
}) {
  const { t } = useTranslation();
  const id: string = useId();
  const label: string = humanize(parameter.name);
  const hint: string = parameter.description ?? "";
  const describedBy: string =
    [hint && `${id}-hint`, errors?.length && `${id}-errors`].filter(Boolean).join(" ") || "";

  return (
    <div className="grid gap-1">
      <label htmlFor={id} className="font-medium">
        {label}
        {!parameter.required && <span className="font-normal text-zinc-600"> ({t("workflows.optional")})</span>}
      </label>
      <TypedInput
        id={id}
        parameter={parameter}
        value={value}
        onChange={onChange}
        describedBy={describedBy || undefined}
        invalid={!!errors?.length}
        typed={references === undefined}
      />
      {hint && (
        <p id={`${id}-hint`} className={hintClass}>
          {hint}
        </p>
      )}
      <FieldErrors id={`${id}-errors`} messages={errors} />
      {references && (
        <ReferenceButtons
          references={references}
          field={label}
          onInsert={(text) => onChange(appendReference(value, text))}
        />
      )}
    </div>
  );
}

/** Select of the catalog's Actions or REActions, grouped by service. */
export function ComponentPicker({
  label,
  entries,
  value,
  onChange,
  errors,
}: {
  label: string;
  entries: CatalogEntry[];
  value: string;
  onChange: (type: string) => void;
  errors?: string[];
}) {
  const { t } = useTranslation();
  const id: string = useId();
  const services: string[] = [...new Set(entries.map((entry) => entry.service))];
  const selected: CatalogEntry | undefined = entries.find((entry) => entry.type === value);

  return (
    <div className="grid gap-1">
      <label htmlFor={id} className="font-medium">
        {label}
      </label>
      <select
        id={id}
        required
        value={value}
        onChange={(e) => onChange(e.target.value)}
        aria-describedby={[selected && `${id}-hint`, errors?.length && `${id}-errors`].filter(Boolean).join(" ") || undefined}
        aria-invalid={!!errors?.length || undefined}
        className={`${inputClass} w-full`}
      >
        <option value="">{t("workflows.choose")}</option>
        {services.map((service) => (
          <optgroup key={service} label={service}>
            {entries
              .filter((entry) => entry.service === service)
              .map((entry) => (
                <option key={entry.type} value={entry.type}>
                  {humanize(entry.component.name)}
                </option>
              ))}
          </optgroup>
        ))}
      </select>
      {selected && (
        <p id={`${id}-hint`} className={hintClass}>
          {selected.component.description}
        </p>
      )}
      <FieldErrors id={`${id}-errors`} messages={errors} />
    </div>
  );
}
