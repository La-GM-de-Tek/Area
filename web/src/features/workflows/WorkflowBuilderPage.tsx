import { useTranslation } from "react-i18next";

const steps = ["trigger", "reactions", "condition"] as const;

export default function WorkflowBuilderPage() {
  const { t } = useTranslation();

  return (
    <>
      <h1 className="mb-6 text-3xl font-bold">{t("workflows.new")}</h1>
      {steps.map((step) => (
        <section key={step} className="mb-4 rounded-lg border border-dashed border-zinc-400 bg-white p-5">
          <h2 className="font-semibold">{t(`workflows.${step}`)}</h2>
        </section>
      ))}
      <button type="button" className="rounded-lg bg-indigo-700 px-4 py-2 font-medium text-white hover:bg-indigo-800">
        {t("workflows.save")}
      </button>
    </>
  );
}
