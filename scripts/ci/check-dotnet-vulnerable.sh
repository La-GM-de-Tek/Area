#!/usr/bin/env bash

# Liste les paquets NuGet vulnérables (directs et transitifs) de server/ avec `dotnet list package --vulnerable` : échoue sur une vulnérabilité High ou Critical, affiche un avertissement pour les autres.
# Lancement : bash scripts/ci/check-dotnet-vulnerable.sh (après dotnet restore ; sévérités bloquantes via BLOCKING_SEVERITIES, défaut "High Critical")

set -euo pipefail
cd "$(git rev-parse --show-toplevel)/server"

BLOCKING_SEVERITIES="${BLOCKING_SEVERITIES:-High Critical}"

report="$(mktemp)"
trap 'rm -f "$report"' EXIT
dotnet list package --vulnerable --include-transitive --format json >"$report"

python3 - "$report" "$BLOCKING_SEVERITIES" <<'PY'
import json
import sys

report = json.load(open(sys.argv[1]))
blocking = {s.lower() for s in sys.argv[2].split()}

found = {}
for project in report.get("projects", []):
    for framework in project.get("frameworks", []):
        for kind in ("topLevelPackages", "transitivePackages"):
            for package in framework.get(kind, []):
                for vuln in package.get("vulnerabilities", []):
                    key = (package["id"], package.get("resolvedVersion", "?"), vuln["advisoryurl"])
                    found[key] = (vuln["severity"], "direct" if kind == "topLevelPackages" else "transitif")

failed = False
for (name, version, url), (severity, kind) in sorted(found.items()):
    level = "error" if severity.lower() in blocking else "warning"
    failed |= level == "error"
    print(f"::{level}::{name} {version} ({kind}) : vulnérabilité {severity}, voir {url}")

if not found:
    print("Aucun paquet NuGet vulnérable connu.")
elif failed:
    print("Mettre à jour le paquet (ou, s'il est transitif, l'ajouter en PackageReference à une version corrigée).")
sys.exit(1 if failed else 0)
PY
