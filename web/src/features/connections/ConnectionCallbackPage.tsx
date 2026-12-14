import { useMutation, useQueryClient } from "@tanstack/react-query";
import { type RefObject, useEffect, useRef } from "react";
import { useTranslation } from "react-i18next";
import { Link, type NavigateFunction, useNavigate, useSearchParams } from "react-router";
import { api } from "../../api/client";
import { linkClass } from "../../components/styles";
import { ApiError } from "../auth/errors";
import { takePendingService } from "./connections";

export default function ConnectionCallbackPage() {
  const { t } = useTranslation();
  const navigate: NavigateFunction = useNavigate();
  const queryClient = useQueryClient();
  const [params] = useSearchParams();
  const code: string | null = params.get("code");
  const error: string | null = params.get("error");
  const sent: RefObject<boolean> = useRef(false);

  const complete = useMutation({
    mutationFn: async (code: string) => {
      const service: string | null = takePendingService();
      if (!service) throw new ApiError(400);
      const { data, response } = await api.POST("/connections/{service}/complete", {
        params: { path: { service } },
        body: { code },
      });
      if (!data) throw new ApiError(response.status);
      return data;
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["connections"] });
      navigate("/connections", { replace: true });
    },
  });
  const { mutate } = complete;

  useEffect(() => {
    if (code && !error && !sent.current) {
      sent.current = true;
      mutate(code);
    }
  }, [code, error, mutate]);

  let message: string | null = null;
  if (error === "access_denied") {
    message = t("connections.errors.access_denied");
  } else if (error || !code || complete.isError) {
    message = t("connections.errors.failed");
  }

  return (
    <>
      <h1 className="mb-6 text-3xl font-bold">{t("connections.title")}</h1>
      {message ? (
        <>
          <p role="alert">{message}</p>
          <Link to="/connections" className={linkClass}>
            {t("connections.back")}
          </Link>
        </>
      ) : (
        <p role="status">{t("connections.connecting")}</p>
      )}
    </>
  );
}
