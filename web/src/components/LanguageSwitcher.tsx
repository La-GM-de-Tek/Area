import { useTranslation } from "react-i18next";

export default function LanguageSwitcher() {
  const { t, i18n } = useTranslation();

  return (
    <select
      aria-label={t("language")}
      value={i18n.resolvedLanguage}
      onChange={(e) => i18n.changeLanguage(e.target.value)}
      className="rounded-lg border border-zinc-400 bg-white px-2 py-1"
    >
      <option value="en">English</option>
      <option value="fr">Français</option>
    </select>
  );
}
