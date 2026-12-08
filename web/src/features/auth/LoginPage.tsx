import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import LanguageSwitcher from "../../components/LanguageSwitcher";

export default function LoginPage() {
  const { t } = useTranslation();

  return (
    <main className="auth">
      <LanguageSwitcher />
      <h1>{t("auth.login")}</h1>
      <form>
        <label>
          {t("auth.username")} <input name="username" autoComplete="username" />
        </label>
        <label>
          {t("auth.password")} <input name="password" type="password" autoComplete="current-password" />
        </label>
        <button type="submit">{t("auth.login")}</button>
      </form>
      <button type="button" className="secondary">
        {t("auth.external")}
      </button>
      <p>
        {t("auth.noAccount")} <Link to="/register">{t("auth.register")}</Link>
      </p>
    </main>
  );
}
