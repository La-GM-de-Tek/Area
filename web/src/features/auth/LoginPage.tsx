import { useMutation } from "@tanstack/react-query";
import { type FormEvent, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, Navigate, type NavigateFunction, useNavigate } from "react-router";
import { api } from "../../api/client";
import AuthCard, { inputClass, linkClass, primaryButtonClass } from "./AuthCard";
import { ApiError, authErrorKey } from "./errors";
import { startOidcLogin } from "./oidc";
import { saveSession, useToken } from "./session";

export default function LoginPage() {
  const { t } = useTranslation();
  const navigate: NavigateFunction = useNavigate();
  const token: string | null = useToken();
  const [redirecting, setRedirecting] = useState<boolean>(false);

  const login = useMutation({
    mutationFn: async (body: { username: string; password: string }) => {
      const { data, response } = await api.POST("/auth/login", { body });
      if (!data) throw new ApiError(response.status);
      return data;
    },
    onSuccess: (session) => {
      saveSession(session);
      navigate("/workflows", { replace: true });
    },
  });

  if (token) return <Navigate to="/workflows" replace />;

  const onSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form: FormData = new FormData(event.currentTarget);
    login.mutate({ username: String(form.get("username")), password: String(form.get("password")) });
  };

  const onGoogle = () => {
    setRedirecting(true);
    void startOidcLogin("google");
  };

  return (
    <AuthCard title={t("auth.login")}>
      <form className="grid gap-4" onSubmit={onSubmit}>
        <label className="grid gap-1 font-medium">
          {t("auth.username")}
          <input name="username" autoComplete="username" required className={inputClass} />
        </label>
        <label className="grid gap-1 font-medium">
          {t("auth.password")}
          <input name="password" type="password" autoComplete="current-password" required className={inputClass} />
        </label>
        {login.isError && (
          <p role="alert" className="text-red-700">
            {t(
              authErrorKey(login.error, {
                401: "auth.errors.invalidCredentials",
                403: "auth.errors.notConfirmed",
              }),
            )}
          </p>
        )}
        <button type="submit" disabled={login.isPending} className={primaryButtonClass}>
          {t("auth.login")}
        </button>
      </form>
      <p className="text-center text-zinc-600">{t("auth.or")}</p>
      <button
        type="button"
        onClick={onGoogle}
        disabled={redirecting}
        className="rounded-lg border border-zinc-400 px-4 py-2 font-medium hover:bg-zinc-50 disabled:opacity-60"
      >
        {t("auth.google")}
      </button>
      <p className="text-zinc-600">
        {t("auth.noAccount")}{" "}
        <Link to="/register" className={linkClass}>
          {t("auth.register")}
        </Link>
      </p>
    </AuthCard>
  );
}
