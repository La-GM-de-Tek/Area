import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import LanguageSwitcher from "../../components/LanguageSwitcher";

export default function LoginPage() {
  const { t } = useTranslation();

  return (
    <main className="mx-auto mt-[10vh] grid max-w-sm gap-4 rounded-lg border border-zinc-200 bg-white p-8">
      <div className="flex justify-end">
        <LanguageSwitcher />
      </div>
      <h1 className="text-3xl font-bold">{t("auth.login")}</h1>
      <form className="grid gap-4">
        <label className="grid gap-1 font-medium">
          {t("auth.username")}
          <input name="username" autoComplete="username" className="rounded-lg border border-zinc-400 px-3 py-2" />
        </label>
        <label className="grid gap-1 font-medium">
          {t("auth.password")}
          <input
            name="password"
            type="password"
            autoComplete="current-password"
            className="rounded-lg border border-zinc-400 px-3 py-2"
          />
        </label>
        <button type="submit" className="rounded-lg bg-indigo-700 px-4 py-2 font-medium text-white hover:bg-indigo-800">
          {t("auth.login")}
        </button>
      </form>
      <button type="button" className="rounded-lg border border-zinc-200 px-4 py-2 font-medium hover:bg-zinc-50">
        {t("auth.external")}
      </button>
      <p className="text-zinc-600">
        {t("auth.noAccount")}{" "}
        <Link to="/register" className="text-indigo-700 underline">
          {t("auth.register")}
        </Link>
      </p>
    </main>
  );
}
