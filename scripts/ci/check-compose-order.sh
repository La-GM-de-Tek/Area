#!/usr/bin/env bash

# Vérifie l'ordre de démarrage imposé dans docker compose : Postgres a un healthcheck et le serveur attend qu'il soit sain (service_healthy) ; le web attend la fin du build mobile (service_completed_successfully) et partage un volume avec lui pour servir client.apk. Si la pile tourne, vérifie aussi l'état réel des conteneurs.
# Lancement : bash scripts/ci/check-compose-order.sh (nécessite un .env, ex. cp .env.example .env ; noms des services via DB_SERVICE, SERVER_SERVICE, WEB_SERVICE, MOBILE_SERVICE)

set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

DB_SERVICE="${DB_SERVICE:-db}"
SERVER_SERVICE="${SERVER_SERVICE:-server}"
WEB_SERVICE="${WEB_SERVICE:-web}"
MOBILE_SERVICE="${MOBILE_SERVICE:-client_mobile}"

config="$(mktemp)"
trap 'rm -f "$config"' EXIT
docker compose config --format json >"$config"

python3 - "$config" "$DB_SERVICE" "$SERVER_SERVICE" "$WEB_SERVICE" "$MOBILE_SERVICE" <<'PY'
import json
import sys

config_path, db, server, web, mobile = sys.argv[1:]
services = json.load(open(config_path))["services"]
errors = []

def depends_on(name, dependency, condition):
    if name not in services:
        errors.append(f"Service {name} absent de docker-compose.yml.")
        return
    if dependency not in services:
        errors.append(f"Service {dependency} absent de docker-compose.yml (exigé par le sujet).")
        return
    got = services[name].get("depends_on", {}).get(dependency, {}).get("condition")
    if got != condition:
        errors.append(
            f"{name} doit attendre {dependency} avec depends_on: {{{dependency}: {{condition: {condition}}}}} "
            f"(trouvé : {got or 'aucune dépendance'})."
        )

if db in services and not services[db].get("healthcheck"):
    errors.append(f"Le service {db} n'a pas de healthcheck : le serveur ne peut pas attendre qu'il soit prêt.")
depends_on(server, db, "service_healthy")
depends_on(web, mobile, "service_completed_successfully")

if web in services and mobile in services:
    def volumes(name):
        return {v.get("source") for v in services[name].get("volumes", []) if v.get("type") == "volume"}
    if not volumes(web) & volumes(mobile):
        errors.append(f"{web} et {mobile} ne partagent aucun volume nommé : client.apk ne peut pas être servi par le web.")

for error in errors:
    print(f"::error file=docker-compose.yml::{error}")
if errors:
    sys.exit(1)
print(f"Ordre de démarrage OK : {db} (healthcheck) → {server}, {mobile} (build terminé) → {web}.")
PY

# Pile démarrée : on contrôle aussi l'état réel des conteneurs.
if [[ -n "$(docker compose ps -q "$DB_SERVICE" 2>/dev/null)" ]]; then
	db_health="$(docker inspect --format '{{if .State.Health}}{{.State.Health.Status}}{{else}}none{{end}}' "$(docker compose ps -q "$DB_SERVICE")")"
	if [[ "$db_health" != healthy ]]; then
		echo "::error::Le conteneur ${DB_SERVICE} n'est pas sain (état du healthcheck : ${db_health})."
		exit 1
	fi
	echo "  → ${DB_SERVICE} : healthcheck ${db_health}"

	mobile_id="$(docker compose ps -a -q "$MOBILE_SERVICE" 2>/dev/null || true)"
	if [[ -n "$mobile_id" ]]; then
		mobile_state="$(docker inspect --format '{{.State.Status}} {{.State.ExitCode}}' "$mobile_id")"
		if [[ "$mobile_state" != "exited 0" ]]; then
			echo "::error::Le build mobile (${MOBILE_SERVICE}) n'est pas terminé avec succès (état : ${mobile_state})."
			exit 1
		fi
		echo "  → ${MOBILE_SERVICE} : build terminé avec succès"
	fi
fi
