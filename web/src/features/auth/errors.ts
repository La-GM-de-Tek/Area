import { requestErrorKey } from "../../api/errors";

export class ApiError extends Error {
  constructor(public readonly status: number) {
    super(`HTTP ${status}`);
  }
}

export function authErrorKey(error: unknown, byStatus: Partial<Record<number, string>> = {}) {
  if (!(error instanceof ApiError)) return requestErrorKey(error);
  if (error.status === 429) return "auth.errors.tooManyRequests";
  return byStatus[error.status] ?? "common.error";
}
