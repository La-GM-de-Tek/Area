import { useTranslation } from "react-i18next";

export default function ConnectionsPage() {
  const { t } = useTranslation();

  return (
    <>
      <h1>{t("connections.title")}</h1>
      <p>{t("connections.empty")}</p>
    </>
  );
}
