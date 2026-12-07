#!/usr/bin/env bash

# Installe Gitleaks (scanner de secrets) depuis la release GitHub officielle, après vérification du SHA-256 de l'archive. Utilisé par le job Gitleaks de ci.yml.
# Lancement : GITLEAKS_VERSION=8.30.1 GITLEAKS_SHA256=<sha256> bash scripts/ci/install-gitleaks.sh (nécessite sudo : installe dans /usr/local/bin)

set -euo pipefail

: "${GITLEAKS_VERSION:?GITLEAKS_VERSION doit être défini}"
: "${GITLEAKS_SHA256:?GITLEAKS_SHA256 doit être défini}"
TMP_DIR="${RUNNER_TEMP:-$(mktemp -d)}"

archive="$TMP_DIR/gitleaks.tar.gz"
curl -sSfL -o "$archive" \
	"https://github.com/gitleaks/gitleaks/releases/download/v${GITLEAKS_VERSION}/gitleaks_${GITLEAKS_VERSION}_linux_x64.tar.gz"

echo "${GITLEAKS_SHA256}  ${archive}" | sha256sum --check --strict

tar -xzf "$archive" -C "$TMP_DIR" gitleaks
sudo install -m 0755 "$TMP_DIR/gitleaks" /usr/local/bin/gitleaks
gitleaks version
