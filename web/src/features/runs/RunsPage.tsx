import { useTranslation } from "react-i18next";

export default function RunsPage() {
  const { t } = useTranslation();

  return (
    <>
      <h1>{t("runs.title")}</h1>
      <p>{t("runs.empty")}</p>
    </>
  );
}
