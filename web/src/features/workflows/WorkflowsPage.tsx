import { useTranslation } from "react-i18next";
import { Link } from "react-router";

export default function WorkflowsPage() {
  const { t } = useTranslation();

  return (
    <>
      <h1 className="mb-6 text-3xl font-bold">{t("workflows.title")}</h1>
      <Link
        to="/workflows/new"
        className="inline-block rounded-lg bg-indigo-700 px-4 py-2 font-medium text-white hover:bg-indigo-800"
      >
        {t("workflows.new")}
      </Link>
      <p className="mt-4 text-zinc-600">{t("workflows.empty")}</p>
    </>
  );
}
