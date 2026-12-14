#!/usr/bin/env bash

# Vérifie que .env.example documente toutes les variables d'environnement lues par le code (server/, web/, mobile/, docker compose), que chacune a un commentaire descriptif, et qu'aucun vrai fichier .env n'est suivi par Git.
# Lancement : bash scripts/ci/check-env-example.sh (depuis n'importe où dans le dépôt)

# Limite connue : ASP.NET Core lit aussi la config via builder.Configuration (ex. Configuration["Jwt:Key"] ← variable Jwt__Key). Ces lectures ne sont pas détectées ici. Elles sont en pratique alimentées par docker-compose.yml (environment: Jwt__Key: ${JWT_KEY}), et ce ${JWT_KEY} est, lui, détecté.

set -euo pipefail

cd "$(git rev-parse --show-toplevel)"

EXAMPLE_FILE=".env.example"

# Variables fournies par les outils (Vite, Node, Expo, CI) ou réservées aux tests (E2E_BASE_URL : URL visée par Playwright ; E2E_SERVER_CONTAINER : conteneur dont Playwright lit les logs).
IGNORED_VARS=(MODE DEV PROD SSR BASE_URL NODE_ENV CI EXPO_OS E2E_BASE_URL E2E_SERVER_CONTAINER)

COMPOSE_FILES=()
for f in docker-compose.yml docker-compose.yaml compose.yml compose.yaml \
	docker-compose.override.yml compose.override.yml; do
	[[ -f "$f" ]] && COMPOSE_FILES+=("$f")
done

GREP_OPTS=(-rhosP
	--exclude-dir=node_modules --exclude-dir=bin --exclude-dir=obj
	--exclude-dir=dist --exclude-dir=build --exclude-dir=.expo
	--exclude-dir=android --exclude-dir=ios)
JS_FILES=(--include='*.ts' --include='*.tsx' --include='*.js'
	--include='*.jsx' --include='*.mjs' --include='*.cjs')

NAME='[A-Za-z_][A-Za-z0-9_]*'

errors=0
tracked_env=$(git ls-files | grep -E '(^|/)\.env(\.[^/]+)?$' | grep -vE '(^|/)\.env\.example$' || true)
if [[ -n "$tracked_env" ]]; then
	while IFS= read -r file; do
		echo "::error file=${file}::Fichier d'environnement réel suivi par Git. Le retirer (git rm --cached), l'ajouter au .gitignore, et révoquer les secrets qu'il contenait."
	done <<<"$tracked_env"
	errors=1
fi

used_vars=$(
	{
		grep "${GREP_OPTS[@]}" --include='*.cs' \
			"GetEnvironmentVariable\\(\\s*\"\\K${NAME}" server || true
		grep "${GREP_OPTS[@]}" "${JS_FILES[@]}" \
			"import\\.meta\\.env\\.\\K${NAME}" web mobile || true
		grep "${GREP_OPTS[@]}" "${JS_FILES[@]}" \
			"process\\.env\\.\\K${NAME}" web mobile || true
		grep "${GREP_OPTS[@]}" "${JS_FILES[@]}" \
			"process\\.env\\[\\s*[\"']\\K${NAME}" web mobile || true
		if ((${#COMPOSE_FILES[@]} > 0)); then
			grep -hoP "(?<!\\$)\\$\\{\\K${NAME}" "${COMPOSE_FILES[@]}" || true
		fi
	} | sort -u
)

used_vars=$(comm -23 <(echo "$used_vars" | sed '/^$/d') \
	<(printf '%s\n' "${IGNORED_VARS[@]}" | sort -u))

if [[ ! -f "$EXAMPLE_FILE" ]]; then
	if [[ -z "$used_vars" ]]; then
		echo "::notice::Pas de ${EXAMPLE_FILE} et aucune variable d'environnement lue par le code : rien à vérifier."
		exit "$errors"
	fi
	echo "::error::${EXAMPLE_FILE} est absent alors que le code lit ces variables :"
	echo "$used_vars" | sed 's/^/  - /'
	exit 1
fi

declared_vars=$(grep -oP "^\\s*(export\\s+)?\\K${NAME}(?==)" "$EXAMPLE_FILE" | sort -u || true)

missing=$(comm -23 <(echo "$used_vars" | sed '/^$/d') <(echo "$declared_vars" | sed '/^$/d'))
if [[ -n "$missing" ]]; then
	while IFS= read -r var; do
		echo "::error file=${EXAMPLE_FILE}::La variable ${var} est lue par le code mais absente de ${EXAMPLE_FILE}. Ajouter une ligne de description (# …) puis ${var}=<valeur d'exemple inoffensive>."
	done <<<"$missing"
	errors=1
fi

unused=$(comm -13 <(echo "$used_vars" | sed '/^$/d') <(echo "$declared_vars" | sed '/^$/d'))
if [[ -n "$unused" ]]; then
	while IFS= read -r var; do
		echo "::warning file=${EXAMPLE_FILE}::La variable ${var} est déclarée mais aucune lecture n'a été détectée dans le code. Reste d'ancien code ?"
	done <<<"$unused"
fi

undocumented=$(awk '
  /^[[:space:]]*$/ { prev_is_comment = 0; next }
  /^[[:space:]]*#/ { prev_is_comment = 1; next }
  /^[[:space:]]*(export[[:space:]]+)?[A-Za-z_][A-Za-z0-9_]*=/ {
    name = $0
    sub(/^[[:space:]]*(export[[:space:]]+)?/, "", name)
    sub(/=.*/, "", name)
    if (!prev_is_comment) print NR ":" name
    prev_is_comment = 0
    next
  }
  { prev_is_comment = 0 }
' "$EXAMPLE_FILE")
if [[ -n "$undocumented" ]]; then
	while IFS=: read -r line var; do
		echo "::error file=${EXAMPLE_FILE},line=${line}::La variable ${var} n'a pas de description. Ajouter un commentaire (# …) sur la ligne juste au-dessus."
	done <<<"$undocumented"
	errors=1
fi

if ((errors == 0)); then
	count=$(echo "$declared_vars" | sed '/^$/d' | wc -l)
	echo "${EXAMPLE_FILE} OK : ${count} variable(s) déclarée(s) et décrite(s), aucune variable manquante."
fi
exit "$errors"
