import { useMutation } from "@tanstack/react-query";
import { type RefObject, useEffect, useRef } from "react";
import { useTranslation } from "react-i18next";
import { Link, useSearchParams } from "react-router";
import { api } from "../../api/client";
import AuthCard, { linkClass } from "./AuthCard";
import { ApiError, authErrorKey } from "./errors";

export default function ConfirmPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const token: string | null = params.get("token");
  const sent: RefObject<boolean> = useRef(false);

  const confirm = useMutation({
    mutationFn: async (token: string) => {
      const { error, response } = await api.POST("/auth/confirm", { body: { token } });
      if (error) throw new ApiError(response.status);
    },
  });
  const { mutate } = confirm;

  useEffect(() => {
    if (token && !sent.current) {
      sent.current = true;
      mutate(token);
    }
  }, [token, mutate]);

  let message: string = t("auth.confirming");
  if (!token || confirm.isError) {
    message = t(authErrorKey(confirm.error ?? new ApiError(400), { 400: "auth.confirmFailed" }));
  } else if (confirm.isSuccess) {
    message = t("auth.confirmed");
  }

  return (
    <AuthCard title={t("auth.confirmTitle")}>
      <p role="status">{message}</p>
      <Link to="/login" className={linkClass}>
        {t("auth.backToLogin")}
      </Link>
    </AuthCard>
  );
}
