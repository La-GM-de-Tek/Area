import { useTranslation } from "react-i18next";
import { NavLink, Outlet } from "react-router";
import LanguageSwitcher from "./LanguageSwitcher";

export default function Layout() {
  const { t } = useTranslation();

  return (
    <>
      <header>
        <nav aria-label={t("nav.label")}>
          <NavLink to="/workflows">{t("nav.workflows")}</NavLink>
          <NavLink to="/connections">{t("nav.services")}</NavLink>
          <NavLink to="/runs">{t("nav.runs")}</NavLink>
          <LanguageSwitcher />
          <NavLink to="/login">{t("nav.logout")}</NavLink>
        </nav>
      </header>
      <main>
        <Outlet />
      </main>
    </>
  );
}
