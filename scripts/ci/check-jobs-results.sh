#!/usr/bin/env bash

# Porte finale de la CI : échoue si un des jobs dont dépend « CI OK » a échoué ou a été annulé (les jobs ignorés sont acceptés).
# Lancement (CI) : RESULTS='${{ toJSON(needs) }}' bash scripts/ci/check-jobs-results.sh En local : RESULTS='{"lint":{"result":"success"}}' bash scripts/ci/check-jobs-results.sh (nécessite jq)

set -euo pipefail

: "${RESULTS:?RESULTS doit contenir toJSON(needs)}"

echo "$RESULTS" | jq -r 'to_entries[] | "\(.key): \(.value.result)"'

if echo "$RESULTS" | jq -e 'any(.[]; .result == "failure" or .result == "cancelled")' >/dev/null; then
	echo "::error::Au moins un job de la CI a échoué ou a été annulé."
	exit 1
fi

echo "Tous les jobs nécessaires sont verts."
