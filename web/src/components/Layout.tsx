import { useTranslation } from "react-i18next";
import { NavLink, Outlet } from "react-router";
import LanguageSwitcher from "./LanguageSwitcher";

const linkClass = ({ isActive }: { isActive: boolean }) =>
  isActive ? "font-semibold" : "text-zinc-600 hover:text-zinc-900";

export default function Layout() {
  const { t } = useTranslation();

  return (
    <>
      <header className="border-b border-zinc-200 bg-white">
        <nav aria-label={t("nav.label")} className="mx-auto flex max-w-5xl items-center gap-6 px-6 py-4">
          <NavLink to="/workflows" className={linkClass}>
            {t("nav.workflows")}
          </NavLink>
          <NavLink to="/connections" className={linkClass}>
            {t("nav.services")}
          </NavLink>
          <NavLink to="/runs" className={linkClass}>
            {t("nav.runs")}
          </NavLink>
          <div className="ml-auto">
            <LanguageSwitcher />
          </div>
          <NavLink to="/login" className={linkClass}>
            {t("nav.logout")}
          </NavLink>
        </nav>
      </header>
      <main className="mx-auto max-w-5xl px-6 py-8">
        <Outlet />
      </main>
    </>
  );
}
