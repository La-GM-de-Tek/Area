import { useTranslation } from "react-i18next";

export default function RunsPage() {
  const { t } = useTranslation();

  return (
    <>
      <h1 className="mb-6 text-3xl font-bold">{t("runs.title")}</h1>
      <p className="text-zinc-600">{t("runs.empty")}</p>
    </>
  );
}
