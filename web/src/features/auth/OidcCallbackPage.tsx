import { useMutation } from "@tanstack/react-query";
import { type RefObject, useEffect, useRef } from "react";
import { useTranslation } from "react-i18next";
import { Link, type NavigateFunction, useNavigate, useSearchParams } from "react-router";
import { api } from "../../api/client";
import AuthCard, { linkClass } from "./AuthCard";
import { ApiError, authErrorKey } from "./errors";
import { takeOidcVerifier } from "./oidc";
import { saveSession } from "./session";

const KNOWN_ERRORS: string[] = ["access_denied", "account_exists", "email_required", "login_failed"];

export default function OidcCallbackPage() {
  const { t } = useTranslation();
  const navigate: NavigateFunction = useNavigate();
  const [params] = useSearchParams();
  const code: string | null = params.get("code");
  const error: string | null = params.get("error");
  const sent: RefObject<boolean> = useRef(false);

  const exchange = useMutation({
    mutationFn: async (code: string) => {
      const codeVerifier: string | null = takeOidcVerifier();
      if (!codeVerifier) throw new ApiError(400);
      const { data, response } = await api.POST("/auth/oidc/exchange", { body: { code, codeVerifier } });
      if (!data) throw new ApiError(response.status);
      return data;
    },
    onSuccess: (session) => {
      saveSession(session);
      navigate("/workflows", { replace: true });
    },
  });
  const { mutate } = exchange;

  useEffect(() => {
    if (code && !error && !sent.current) {
      sent.current = true;
      mutate(code);
    }
  }, [code, error, mutate]);

  let message: string | null = null;
  if (error) {
    message = t(`auth.errors.${KNOWN_ERRORS.includes(error) ? error : "login_failed"}`);
  } else if (!code) {
    message = t("auth.errors.login_failed");
  } else if (exchange.isError) {
    message = t(authErrorKey(exchange.error, { 400: "auth.errors.login_failed" }));
  }

  return (
    <AuthCard title={t("auth.login")}>
      {message ? (
        <>
          <p role="alert">{message}</p>
          <Link to="/login" className={linkClass}>
            {t("auth.backToLogin")}
          </Link>
        </>
      ) : (
        <p role="status">{t("auth.signingIn")}</p>
      )}
    </AuthCard>
  );
}
