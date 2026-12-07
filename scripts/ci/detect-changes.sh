#!/usr/bin/env bash

# Décide quels jobs de la CI lancer (server, web, mobile, compose) : un job tourne si son dossier existe ET (il a changé OU FORCE_ALL=true). Écrit le résultat dans $GITHUB_OUTPUT et un tableau récapitulatif dans $GITHUB_STEP_SUMMARY.
# Lancement : FORCE_ALL=true bash scripts/ci/detect-changes.sh (en local, tout s'affiche sur stdout)

set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

FORCE_ALL="${FORCE_ALL:-false}"
SERVER_CHANGED="${SERVER_CHANGED:-false}"
WEB_CHANGED="${WEB_CHANGED:-false}"
MOBILE_CHANGED="${MOBILE_CHANGED:-false}"
TARGETS_MAIN="${TARGETS_MAIN:-false}"
GITHUB_OUTPUT="${GITHUB_OUTPUT:-/dev/stdout}"
GITHUB_STEP_SUMMARY="${GITHUB_STEP_SUMMARY:-/dev/stdout}"

decide() {
	local exists="$1" changed="$2"
	if [[ "$exists" == true && ("$FORCE_ALL" == true || "$changed" == true) ]]; then
		echo true
	else
		echo false
	fi
}

any_file() {
	local pattern
	for pattern in "$@"; do
		if compgen -G "$pattern" >/dev/null; then
			echo true
			return
		fi
	done
	echo false
}

server_exists=$(any_file 'server/*.sln' 'server/*.slnx' 'server/*.csproj')
web_exists=$(any_file 'web/package.json')
mobile_exists=$(any_file 'mobile/package.json')
compose_exists=$(any_file 'docker-compose.yml' 'docker-compose.yaml' 'compose.yml' 'compose.yaml')

server=$(decide "$server_exists" "$SERVER_CHANGED")
web=$(decide "$web_exists" "$WEB_CHANGED")
mobile=$(decide "$mobile_exists" "$MOBILE_CHANGED")
compose=$(decide "$compose_exists" "$TARGETS_MAIN")

{
	echo "server=$server"
	echo "web=$web"
	echo "mobile=$mobile"
	echo "compose=$compose"
} >>"$GITHUB_OUTPUT"

{
	echo "### Jobs lancés"
	echo "| Partie | Dossier présent | Lancé |"
	echo "| --- | :-: | :-: |"
	echo "| Back-end (server/) | $server_exists | $server |"
	echo "| Web (web/) | $web_exists | $web |"
	echo "| Mobile (mobile/) | $mobile_exists | $mobile |"
	echo "| Docker Compose | $compose_exists | $compose |"
} >>"$GITHUB_STEP_SUMMARY"
