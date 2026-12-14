import { useMutation } from "@tanstack/react-query";
import type { FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import { api } from "../../api/client";
import AuthCard, { inputClass, linkClass, primaryButtonClass } from "./AuthCard";
import { ApiError, authErrorKey } from "./errors";

type RegisterBody = { username: string; email: string; password: string };

export default function RegisterPage() {
  const { t } = useTranslation();

  const register = useMutation({
    mutationFn: async (body: RegisterBody) => {
      const { data, response } = await api.POST("/auth/register", { body });
      if (!data) throw new ApiError(response.status);
      return data;
    },
  });

  const onSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form: FormData = new FormData(event.currentTarget);
    register.mutate({
      username: String(form.get("username")),
      email: String(form.get("email")),
      password: String(form.get("password")),
    });
  };

  if (register.isSuccess) {
    return (
      <AuthCard title={t("auth.register")}>
        <p role="status">{t("auth.checkEmail", { email: register.data.email })}</p>
        <Link to="/login" className={linkClass}>
          {t("auth.backToLogin")}
        </Link>
      </AuthCard>
    );
  }

  return (
    <AuthCard title={t("auth.register")}>
      <form className="grid gap-4" onSubmit={onSubmit}>
        <div className="grid gap-1">
          <label className="grid gap-1 font-medium">
            {t("auth.username")}
            <input
              name="username"
              autoComplete="username"
              required
              minLength={3}
              maxLength={32}
              pattern="[A-Za-z0-9._\-]{3,32}"
              aria-describedby="username-rules"
              className={inputClass}
            />
          </label>
          <span id="username-rules" className="text-sm font-normal text-zinc-600">
            {t("auth.usernameRules")}
          </span>
        </div>
        <label className="grid gap-1 font-medium">
          {t("auth.email")}
          <input name="email" type="email" autoComplete="email" required className={inputClass} />
        </label>
        <div className="grid gap-1">
          <label className="grid gap-1 font-medium">
            {t("auth.password")}
            <input
              name="password"
              type="password"
              autoComplete="new-password"
              required
              minLength={8}
              maxLength={128}
              aria-describedby="password-rules"
              className={inputClass}
            />
          </label>
          <span id="password-rules" className="text-sm font-normal text-zinc-600">
            {t("auth.passwordRules")}
          </span>
        </div>
        {register.isError && (
          <p role="alert" className="text-red-700">
            {t(authErrorKey(register.error, { 400: "auth.errors.invalid", 409: "auth.errors.taken" }))}
          </p>
        )}
        <button type="submit" disabled={register.isPending} className={primaryButtonClass}>
          {t("auth.createAccount")}
        </button>
      </form>
      <p className="text-zinc-600">
        {t("auth.alreadyRegistered")}{" "}
        <Link to="/login" className={linkClass}>
          {t("auth.login")}
        </Link>
      </p>
    </AuthCard>
  );
}
