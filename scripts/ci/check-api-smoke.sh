#!/usr/bin/env bash

# Smoke test de l'API sur la pile docker compose démarrée : crée un compte, le confirme avec le lien écrit dans les logs du serveur, se connecte, puis lit /auth/me, /connections et /about.json avec le jeton (routes de docs/openapi.yaml). Ignoré, avec un avertissement, tant que le serveur n'expose pas encore /auth/register et /auth/login.
# Lancement : docker compose up -d && bash scripts/ci/check-api-smoke.sh (URL via SERVER_URL)

set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

SERVER_URL="${SERVER_URL:-http://localhost:8080}"

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

# Appelle l'API : écrit le corps dans $TMP_DIR/body et affiche le code HTTP.
call() {
	local method="$1" path="$2" body="${3:-}" token="${4:-}"
	local args=(-sS -o "$TMP_DIR/body" -w '%{http_code}' --max-time 15 -X "$method" -H 'Accept: application/json')
	[[ -n "$body" ]] && args+=(-H 'Content-Type: application/json' --data "$body")
	[[ -n "$token" ]] && args+=(-H "Authorization: Bearer ${token}")
	curl "${args[@]}" "${SERVER_URL}${path}"
}

expect() {
	local what="$1" expected="$2" got="$3"
	if [[ "$got" != "$expected" ]]; then
		echo "::error::${what} : HTTP ${got} au lieu de ${expected}. Réponse : $(head -c 500 "$TMP_DIR/body")"
		exit 1
	fi
	echo "  → ${what} : HTTP ${got}"
}

if ! curl -sS --fail --max-time 10 -o "$TMP_DIR/openapi.json" "${SERVER_URL}/openapi/v1.json"; then
	echo "::error::${SERVER_URL}/openapi/v1.json est injoignable."
	exit 1
fi
if ! python3 -c 'import json, sys
paths = json.load(open(sys.argv[1]))["paths"]
sys.exit(0 if {"/auth/register", "/auth/login"} <= paths.keys() else 1)' "$TMP_DIR/openapi.json"; then
	echo "::warning::Le serveur n'expose pas encore /auth/register et /auth/login : smoke test de l'API ignoré."
	exit 0
fi

suffix="$(date +%s)$RANDOM"
username="smoke${suffix}"
password="Smoke-${suffix}-pass"
credentials="{\"username\":\"${username}\",\"password\":\"${password}\"}"

echo "Smoke test de l'API sur ${SERVER_URL} (compte ${username})…"
expect "Inscription (POST /auth/register)" 201 \
	"$(call POST /auth/register "{\"username\":\"${username}\",\"email\":\"${username}@example.com\",\"password\":\"${password}\"}")"

# Sans SMTP_USER (cas de la CI), le serveur écrit le mail de confirmation dans ses logs : on y lit le jeton du compte créé.
confirm_token=""
for _ in $(seq 1 10); do
	confirm_token="$(docker compose logs --no-color --no-log-prefix server 2>/dev/null |
		grep -A6 "mail to ${username}@example.com " | grep -oE 'confirm\?token=[A-Za-z0-9_-]+' | tail -n 1 | cut -d= -f2 || true)"
	[[ -n "$confirm_token" ]] && break
	sleep 1
done
if [[ -z "$confirm_token" ]]; then
	echo "::error::Lien de confirmation introuvable dans les logs du serveur (SMTP_USER doit être vide pour ce test)."
	exit 1
fi
expect "Confirmation du compte (POST /auth/confirm)" 204 \
	"$(call POST /auth/confirm "{\"token\":\"${confirm_token}\"}")"

expect "Connexion (POST /auth/login)" 200 "$(call POST /auth/login "$credentials")"
token="$(python3 -c 'import json, sys; print(json.load(open(sys.argv[1]))["token"])' "$TMP_DIR/body")"

expect "Utilisateur courant (GET /auth/me)" 200 "$(call GET /auth/me "" "$token")"
python3 -c 'import json, sys
user = json.load(open(sys.argv[1]))
assert user["username"] == sys.argv[2], f"/auth/me renvoie {user["username"]!r} au lieu de {sys.argv[2]!r}"' "$TMP_DIR/body" "$username"

expect "Services connectés (GET /connections)" 200 "$(call GET /connections "" "$token")"
expect "Catalogue des services (GET /about.json)" 200 "$(call GET /about.json "" "$token")"

expect "Sans jeton, /auth/me est refusé" 401 "$(call GET /auth/me)"

echo "Smoke test de l'API OK."
