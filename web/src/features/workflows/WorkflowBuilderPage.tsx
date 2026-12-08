import { useTranslation } from "react-i18next";

export default function WorkflowBuilderPage() {
  const { t } = useTranslation();

  return (
    <>
      <h1>{t("workflows.new")}</h1>
      <section>
        <h2>{t("workflows.trigger")}</h2>
      </section>
      <section>
        <h2>{t("workflows.reactions")}</h2>
      </section>
      <section>
        <h2>{t("workflows.condition")}</h2>
      </section>
      <button type="button">{t("workflows.save")}</button>
    </>
  );
}
