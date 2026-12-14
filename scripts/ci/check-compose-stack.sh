#!/usr/bin/env bash

# Smoke test de la pile docker compose déjà démarrée : attend le serveur (:8080), valide /about.json contre docs/schemas/about.schema.json, puis vérifie que le client web (:8081) répond et sert un vrai APK sur /client.apk.
# Lancement : docker compose up -d && bash scripts/ci/check-compose-stack.sh (URLs et délais modifiables via SERVER_URL, WEB_URL, *_TIMEOUT ; nécessite pipx ou uvx)

set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

SERVER_URL="${SERVER_URL:-http://localhost:8080}"
WEB_URL="${WEB_URL:-http://localhost:8081}"
SERVER_TIMEOUT="${SERVER_TIMEOUT:-180}"
WEB_TIMEOUT="${WEB_TIMEOUT:-180}"
APK_TIMEOUT="${APK_TIMEOUT:-1500}"
SCHEMA_FILE="docs/schemas/about.schema.json"
CHECK_JSONSCHEMA_VERSION="0.39.0"

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

http_code() {
	curl -s -o /dev/null -w '%{http_code}' --max-time 10 "$1" || true
}

wait_for() {
	local url="$1" timeout="$2" expected="$3"
	local start code
	start=$(date +%s)
	echo "Attente de ${url} (max ${timeout}s)…"
	while true; do
		code=$(http_code "$url")
		if [[ "$expected" == any && "$code" != 000 ]] || [[ "$code" == 200 ]]; then
			echo "  → ${url} répond (HTTP ${code}) après $(($(date +%s) - start))s"
			return 0
		fi
		if (($(date +%s) - start >= timeout)); then
			echo "::error::${url} ne répond pas comme attendu après ${timeout}s (dernier code HTTP : ${code})."
			return 1
		fi
		sleep 5
	done
}

wait_for "${SERVER_URL}/" "$SERVER_TIMEOUT" any

echo "Vérification de ${SERVER_URL}/about.json…"
about="$TMP_DIR/about.json"
if ! curl -sS --fail --max-time 10 -o "$about" "${SERVER_URL}/about.json"; then
	echo "::error::GET ${SERVER_URL}/about.json a échoué."
	exit 1
fi
if command -v pipx >/dev/null; then
	pipx run --spec "check-jsonschema==${CHECK_JSONSCHEMA_VERSION}" \
		check-jsonschema --schemafile "$SCHEMA_FILE" "$about"
elif command -v uvx >/dev/null; then
	uvx "check-jsonschema@${CHECK_JSONSCHEMA_VERSION}" --schemafile "$SCHEMA_FILE" "$about"
else
	echo "::error::Ni pipx ni uvx n'est installé : impossible de valider /about.json."
	exit 1
fi
python3 -c 'import json, sys
s = json.load(open(sys.argv[1]))["server"]["services"]
print(f"  → {len(s)} service(s) exposé(s) : " + ", ".join(x["name"] for x in s))' "$about"

wait_for "${WEB_URL}/" "$WEB_TIMEOUT" 200

wait_for "${WEB_URL}/client.apk" "$APK_TIMEOUT" 200
apk="$TMP_DIR/client.apk"
curl -sS --fail --max-time 120 -o "$apk" "${WEB_URL}/client.apk"

if [[ "$(head -c 4 "$apk" | od -An -tx1 | tr -d ' \n')" != "504b0304" ]]; then
	echo "::error::${WEB_URL}/client.apk n'est pas une archive ZIP/APK (page HTML servie à la place ?)."
	exit 1
fi
if ! unzip -l "$apk" | grep -q ' AndroidManifest.xml$'; then
	echo "::error::${WEB_URL}/client.apk est un ZIP mais ne contient pas d'AndroidManifest.xml : ce n'est pas un APK."
	exit 1
fi
echo "  → client.apk OK ($(du -h "$apk" | cut -f1))"

echo "Toutes les exigences docker compose P0 sont respectées."
