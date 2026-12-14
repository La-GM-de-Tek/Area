#!/usr/bin/env bash

# Vérifie que les messages de commit d'une PR et son titre suivent Conventional Commits (feat: …, fix: …, docs: …), avec commitlint et la config @commitlint/config-conventional, installés à une version figée.
# Lancement : FROM=origin/dev TO=HEAD PR_TITLE="feat: …" bash scripts/ci/check-commits.sh (PR_TITLE est facultatif ; les commits de merge sont ignorés par commitlint)

set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

: "${FROM:?FROM doit être le commit de base (ex. origin/dev)}"
TO="${TO:-HEAD}"
COMMITLINT_VERSION="${COMMITLINT_VERSION:-21.3.0}"
TOOLS_DIR="${RUNNER_TEMP:-$(mktemp -d)}/commitlint"

npm install --silent --no-audit --no-fund --prefix "$TOOLS_DIR" \
	"@commitlint/cli@${COMMITLINT_VERSION}" "@commitlint/config-conventional@${COMMITLINT_VERSION}"

# --extends avec un chemin absolu : la config est trouvée sans package.json à la racine du dépôt.
commitlint() {
	"$TOOLS_DIR/node_modules/.bin/commitlint" \
		--extends "$TOOLS_DIR/node_modules/@commitlint/config-conventional/lib/index.js" "$@"
}

# Commits déjà fusionnés dans dev avant que commitlint ne soit bloquant : les reformuler réécrirait l'historique partagé.
LEGACY_COMMITS=(
	aef880cf3e5949416beda64e461af4cad419e1de # add: swagger prevision (PR #31)
)

is_legacy() {
	local sha="$1" legacy
	for legacy in "${LEGACY_COMMITS[@]}"; do
		[[ "$sha" == "$legacy"* ]] && return 0
	done
	return 1
}

errors=0
failed=0

echo "Commits de ${FROM} à ${TO} :"
git log --format='  %h %s' "${FROM}..${TO}"
# Les merges sont ignorés, comme le fait commitlint --from/--to.
while read -r sha; do
	if is_legacy "$sha"; then
		echo "Ignoré (antérieur à commitlint) : $(git log -1 --format='%h %s' "$sha")"
		continue
	fi
	if ! git log -1 --format=%B "$sha" | commitlint --verbose; then
		failed=1
	fi
done < <(git rev-list --no-merges "${FROM}..${TO}")
if ((failed)); then
	echo "::error::Au moins un message de commit ne suit pas Conventional Commits (type: description, ex. « feat: add weather connector »). Corriger avec git rebase -i puis reword."
	errors=1
fi

if [[ -n "${PR_TITLE:-}" ]]; then
	echo "Titre de la PR : ${PR_TITLE}"
	if ! printf '%s\n' "$PR_TITLE" | commitlint --verbose; then
		echo "::error::Le titre de la PR ne suit pas Conventional Commits (ex. « feat: implement weather triggers »)."
		errors=1
	fi
fi

exit "$errors"
