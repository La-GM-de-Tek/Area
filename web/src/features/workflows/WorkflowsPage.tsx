import { useTranslation } from "react-i18next";
import { Link } from "react-router";

export default function WorkflowsPage() {
  const { t } = useTranslation();

  return (
    <>
      <h1>{t("workflows.title")}</h1>
      <Link to="/workflows/new" className="button">
        {t("workflows.new")}
      </Link>
      <p>{t("workflows.empty")}</p>
    </>
  );
}
