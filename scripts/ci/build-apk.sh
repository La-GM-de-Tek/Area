#!/usr/bin/env bash

# Construit l'APK Android de l'app Expo (mobile/) : génère le projet natif avec expo prebuild puis lance Gradle (assembleRelease, signé avec la clé de debug du template Expo). Copie l'APK vers le chemin demandé.
# Lancement : bash scripts/ci/build-apk.sh [chemin de sortie, défaut mobile/dist/client.apk] (nécessite npm ci dans mobile/, Java 17 et le SDK Android : ANDROID_HOME)

set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

OUTPUT="$(realpath -m "${1:-mobile/dist/client.apk}")"

: "${ANDROID_HOME:?ANDROID_HOME doit pointer vers le SDK Android}"

cd mobile

# prebuild réécrit les scripts android/ios de package.json : on le sauvegarde pour le remettre tel quel.
backup="$(mktemp)"
cp package.json "$backup"
trap 'cp "$backup" package.json; rm -f "$backup"' EXIT

# --no-install : les dépendances viennent déjà de npm ci ; --clean : repart d'un dossier android/ neuf.
CI=1 npx --no-install expo prebuild --platform android --no-install --clean

(cd android && ./gradlew assembleRelease --no-daemon --console=plain)

mkdir -p "$(dirname "$OUTPUT")"
cp android/app/build/outputs/apk/release/app-release.apk "$OUTPUT"

if ! unzip -l "$OUTPUT" | grep -q ' AndroidManifest.xml$'; then
	echo "::error::${OUTPUT} ne contient pas d'AndroidManifest.xml : ce n'est pas un APK valide."
	exit 1
fi
echo "APK construit : ${OUTPUT} ($(du -h "$OUTPUT" | cut -f1))"
