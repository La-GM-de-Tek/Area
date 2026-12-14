const VERIFIER_KEY: string = "area.oidc.verifier";

export const OIDC_CALLBACK_PATH: string = "/auth/callback";

function base64url(bytes: Uint8Array) {
  return btoa(String.fromCharCode(...bytes))
    .replace(/\+/g, "-")
    .replace(/\//g, "_")
    .replace(/=+$/, "");
}

export async function startOidcLogin(provider: "google") {
  const verifier: string = base64url(crypto.getRandomValues(new Uint8Array(32)));
  const digest: ArrayBuffer = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(verifier));
  sessionStorage.setItem(VERIFIER_KEY, verifier);

  const params: URLSearchParams = new URLSearchParams({
    redirect_uri: `${window.location.origin}${OIDC_CALLBACK_PATH}`,
    code_challenge: base64url(new Uint8Array(digest)),
  });
  window.location.assign(`/api/auth/oidc/${provider}/start?${params}`);
}

export function takeOidcVerifier() {
  const verifier: string | null = sessionStorage.getItem(VERIFIER_KEY);
  sessionStorage.removeItem(VERIFIER_KEY);
  return verifier;
}
