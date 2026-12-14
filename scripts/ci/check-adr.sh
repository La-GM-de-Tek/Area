#!/usr/bin/env bash

# Vérifie les ADR de docs/adr/ (ENG-ADR) : chaque fichier NNNN-titre.md a un titre, un statut et les sections Contexte, Décision et Conséquences ; il en faut au moins ADR_MIN (3), dont un sur le moteur de workflows. Avant ADR_DEADLINE, un nombre insuffisant n'est qu'un avertissement.
# Lancement : bash scripts/ci/check-adr.sh (modèle : docs/adr/0000-template.md ; ADR_MIN et ADR_DEADLINE au format AAAA-MM-JJ modifiables)

set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

ADR_DIR="docs/adr"
ADR_MIN="${ADR_MIN:-3}"
ADR_DEADLINE="${ADR_DEADLINE:-}"

errors=0
count=0
engine=0

shopt -s nullglob
for file in "$ADR_DIR"/[0-9][0-9][0-9][0-9]-*.md; do
	[[ "$(basename "$file")" == 0000-* ]] && continue
	count=$((count + 1))

	title="$(grep -m1 '^# ' "$file" || true)"
	if [[ -z "$title" ]]; then
		echo "::error file=${file},line=1::L'ADR n'a pas de titre (# NNNN. Titre)."
		errors=1
	fi
	if ! grep -qiE '^[-*]?[[:space:]]*(statut|status)[[:space:]]*:' "$file"; then
		echo "::error file=${file}::L'ADR n'a pas de ligne « Statut : … »."
		errors=1
	fi
	for section in 'Contexte|Context' 'Décision|Decision' 'Conséquences|Consequences'; do
		if ! grep -qiE "^##[[:space:]]+(${section})" "$file"; then
			echo "::error file=${file}::Section « ## ${section%%|*} » absente (voir ${ADR_DIR}/0000-template.md)."
			errors=1
		fi
	done
	if grep -qiE 'moteur|engine|workflow' <<<"$title"; then
		engine=1
	fi
done

problems=()
((count >= ADR_MIN)) || problems+=("${count} ADR dans ${ADR_DIR}/, il en faut au moins ${ADR_MIN}.")
((engine == 1)) || problems+=("Aucun ADR sur le moteur de workflows (son titre doit contenir « moteur », « engine » ou « workflow »).")

if ((${#problems[@]} > 0)); then
	level=error
	if [[ -n "$ADR_DEADLINE" && "$(date -u +%F)" < "$ADR_DEADLINE" ]]; then
		level=warning
	fi
	for problem in "${problems[@]}"; do
		echo "::${level}::${problem} (ENG-ADR, bloquant à partir du ${ADR_DEADLINE:-jour même})"
	done
	[[ "$level" == error ]] && errors=1
fi

if ((errors == 0 && ${#problems[@]} == 0)); then
	echo "ADR OK : ${count} ADR, dont au moins un sur le moteur de workflows."
fi
exit "$errors"
