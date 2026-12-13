#!/usr/bin/env bash

# Smoke test de l'API sur la pile docker compose démarrée : crée un compte, se connecte, puis lit /auth/me, /connections et /about.json avec le jeton (routes de docs/openapi.yaml). Ignoré, avec un avertissement, tant que le serveur n'expose pas encore /auth/register et /auth/login.
# Lancement : docker compose up -d && bash scripts/ci/check-api-smoke.sh (URL via SERVER_URL)

set -euo pipefail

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

code="$(call POST /auth/login "$credentials")"
if [[ "$code" == 403 ]]; then
	echo "::error::POST /auth/login renvoie 403 : le compte doit être confirmé par mail. Donner à la CI un moyen de confirmer (ex. Mailpit dans un docker-compose.ci.yml) puis appeler POST /auth/confirm ici."
	exit 1
fi
expect "Connexion (POST /auth/login)" 200 "$code"
token="$(python3 -c 'import json, sys; print(json.load(open(sys.argv[1]))["token"])' "$TMP_DIR/body")"

expect "Utilisateur courant (GET /auth/me)" 200 "$(call GET /auth/me "" "$token")"
python3 -c 'import json, sys
user = json.load(open(sys.argv[1]))
assert user["username"] == sys.argv[2], f"/auth/me renvoie {user["username"]!r} au lieu de {sys.argv[2]!r}"' "$TMP_DIR/body" "$username"

expect "Services connectés (GET /connections)" 200 "$(call GET /connections "" "$token")"
expect "Catalogue des services (GET /about.json)" 200 "$(call GET /about.json "" "$token")"

expect "Sans jeton, /auth/me est refusé" 401 "$(call GET /auth/me)"

echo "Smoke test de l'API OK."
