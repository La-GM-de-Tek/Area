import { type QueryClient, useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { Navigate, NavLink, Outlet, type NavigateFunction, useNavigate } from "react-router";
import { api } from "../api/client";
import { clearSession, useToken } from "../features/auth/session";
import LanguageSwitcher from "./LanguageSwitcher";

const linkClass = ({ isActive }: { isActive: boolean }) =>
  isActive ? "font-semibold" : "text-zinc-600 hover:text-zinc-900";

export default function Layout() {
  const { t } = useTranslation();
  const token: string | null = useToken();
  const navigate: NavigateFunction = useNavigate();
  const queryClient: QueryClient = useQueryClient();

  const me = useQuery({
    queryKey: ["me", token],
    enabled: token !== null,
    queryFn: async () => {
      const { data, error } = await api.GET("/auth/me");
      if (error) throw error;
      return data;
    },
  });

  if (!token) return <Navigate to="/login" replace />;

  const logout = async () => {
    await api.POST("/auth/logout").catch(() => undefined);
    clearSession();
    queryClient.clear();
    navigate("/login", { replace: true });
  };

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
          <div className="ml-auto flex items-center gap-4">
            {me.data && <span className="text-zinc-600">{t("nav.signedInAs", { username: me.data.username })}</span>}
            <LanguageSwitcher />
          </div>
          <button type="button" onClick={logout} className="text-zinc-600 hover:text-zinc-900">
            {t("nav.logout")}
          </button>
        </nav>
      </header>
      <main className="mx-auto max-w-5xl px-6 py-8">
        <Outlet />
      </main>
    </>
  );
}
