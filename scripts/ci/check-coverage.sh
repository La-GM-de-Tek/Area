#!/usr/bin/env bash

# Vérifie la couverture de code produite par `dotnet test --collect:"XPlat Code Coverage"` (coverlet, format Cobertura) : affiche la couverture de chaque projet et échoue si un projet surveillé (par défaut Area.Core, le moteur) passe sous le seuil.
# Lancement : bash scripts/ci/check-coverage.sh [dossier des résultats, défaut server/coverage] (seuil via COVERAGE_MIN, défaut 60 ; projets surveillés via COVERAGE_PACKAGES, séparés par des espaces)

set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

RESULTS_DIR="${1:-server/coverage}"
COVERAGE_MIN="${COVERAGE_MIN:-60}"
COVERAGE_PACKAGES="${COVERAGE_PACKAGES:-Area.Core}"
GITHUB_STEP_SUMMARY="${GITHUB_STEP_SUMMARY:-/dev/stdout}"

mapfile -t reports < <(find "$RESULTS_DIR" -name 'coverage.cobertura.xml' 2>/dev/null)
if ((${#reports[@]} == 0)); then
	echo "::error::Aucun coverage.cobertura.xml dans ${RESULTS_DIR}. Lancer : dotnet test --collect:\"XPlat Code Coverage\" --results-directory coverage"
	exit 1
fi

python3 - "$COVERAGE_MIN" "$COVERAGE_PACKAGES" "$GITHUB_STEP_SUMMARY" "${reports[@]}" <<'PY'
import sys
import xml.etree.ElementTree as ET

minimum = float(sys.argv[1])
watched = set(sys.argv[2].split())
summary_path = sys.argv[3]
reports = sys.argv[4:]

# Plusieurs rapports possibles (un par projet de test) : une ligne est couverte si au moins un rapport l'a exécutée.
# Seules les lignes au niveau des classes comptent (les mêmes lignes sont répétées sous chaque méthode).
hits = {}
for report in reports:
    for package in ET.parse(report).getroot().iter("package"):
        seen = hits.setdefault(package.get("name"), {})
        for cls in package.iter("class"):
            for line in cls.findall("./lines/line"):
                key = (cls.get("filename"), line.get("number"))
                seen[key] = seen.get(key, False) or int(line.get("hits", "0")) > 0
lines = {name: (sum(seen.values()), len(seen)) for name, seen in hits.items()}

rows = ["### Couverture des tests (.NET)", "", "| Projet | Lignes couvertes | Couverture | Seuil |", "| --- | ---: | ---: | :-: |"]
failed = []
for name in sorted(lines):
    covered, total = lines[name]
    rate = 100 * covered / total if total else 100.0
    rule = f"≥ {minimum:g} %" if name in watched else "—"
    status = ""
    if name in watched and rate < minimum:
        failed.append(name)
        status = " ❌"
    rows.append(f"| {name} | {covered}/{total} | {rate:.1f} %{status} | {rule} |")
    print(f"{name}: {rate:.1f} % ({covered}/{total} lignes)")

missing = watched - lines.keys()
for name in sorted(missing):
    print(f"::warning::Le projet {name} n'apparaît dans aucun rapport de couverture (aucun test ne le charge ?).")

with open(summary_path, "a", encoding="utf-8") as summary:
    summary.write("\n".join(rows) + "\n")

for name in failed:
    covered, total = lines[name]
    print(f"::error::Couverture de {name} sous le seuil : {100 * covered / total:.1f} % < {minimum:g} %. Ajouter des tests.")
sys.exit(1 if failed else 0)
PY
