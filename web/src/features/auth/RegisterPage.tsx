import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import LanguageSwitcher from "../../components/LanguageSwitcher";

export default function RegisterPage() {
  const { t } = useTranslation();

  return (
    <main className="auth">
      <LanguageSwitcher />
      <h1>{t("auth.register")}</h1>
      <form>
        <label>
          {t("auth.username")} <input name="username" autoComplete="username" />
        </label>
        <label>
          {t("auth.password")} <input name="password" type="password" autoComplete="new-password" />
        </label>
        <button type="submit">{t("auth.createAccount")}</button>
      </form>
      <p>
        {t("auth.alreadyRegistered")} <Link to="/login">{t("auth.login")}</Link>
      </p>
    </main>
  );
}
