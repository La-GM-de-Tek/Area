#!/usr/bin/env bash

# Installe Trivy (scanner de vulnérabilités des images Docker) depuis la release GitHub officielle, après vérification du SHA-256 de l'archive. Utilisé par le job images de cd.yml.
# Lancement : TRIVY_VERSION=0.76.2 TRIVY_SHA256=<sha256> bash scripts/ci/install-trivy.sh (nécessite sudo : installe dans /usr/local/bin)

set -euo pipefail

: "${TRIVY_VERSION:?TRIVY_VERSION doit être défini}"
: "${TRIVY_SHA256:?TRIVY_SHA256 doit être défini}"
TMP_DIR="${RUNNER_TEMP:-$(mktemp -d)}"

archive="$TMP_DIR/trivy.tar.gz"
curl -sSfL -o "$archive" \
	"https://github.com/aquasecurity/trivy/releases/download/v${TRIVY_VERSION}/trivy_${TRIVY_VERSION}_Linux-64bit.tar.gz"

echo "${TRIVY_SHA256}  ${archive}" | sha256sum --check --strict

tar -xzf "$archive" -C "$TMP_DIR" trivy
sudo install -m 0755 "$TMP_DIR/trivy" /usr/local/bin/trivy
trivy --version
