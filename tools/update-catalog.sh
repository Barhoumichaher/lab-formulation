#!/usr/bin/env bash
# Régénère le catalogue des paquets NuGet internes utilisés par une solution (version Linux/macOS de update-catalog.ps1).
# Utilisation : tools/update-catalog.sh <solution> [préfixe] [dossier de sortie] [dossier INJECTION-DEPENDANCES.md]
# Exemple     : tools/update-catalog.sh consumer-api/Demo.slnx Noventra. consumer-api/.github/skills/nuget-internes/references
set -euo pipefail

SOLUTION="${1:?Indique la solution ou le projet}"
PREFIX="${2:-Noventra.}"
OUT="${3:-.github/skills/nuget-internes/references}"
DI_OUT="${4:-}"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

CACHE="$(dotnet nuget locals global-packages --list | sed 's/^global-packages:[[:space:]]*//')"
JSON="$(dotnet list "$SOLUTION" package --include-transitive --format json)"
mkdir -p "$OUT"
rm -f "$OUT"/*.md

# Liste des .nupkg à lire + écriture de PROJETS.md (projet -> version)
mapfile -t FILES < <(printf '%s' "$JSON" | python3 -c '
import json, sys, os
prefix, cache, out = sys.argv[1], sys.argv[2], sys.argv[3]
data = json.load(sys.stdin)
packages, rows = set(), set()
for project in data.get("projects", []):
    name = os.path.splitext(os.path.basename(project["path"]))[0]
    for fw in project.get("frameworks", []):
        top = {p["id"] for p in fw.get("topLevelPackages", [])}
        for p in fw.get("topLevelPackages", []) + fw.get("transitivePackages", []):
            if p["id"].startswith(prefix):
                packages.add((p["id"].lower(), p["resolvedVersion"]))
                rows.add((name, p["id"], p["resolvedVersion"], "directe" if p["id"] in top else "transitive"))
with open(os.path.join(out, "PROJETS.md"), "w", encoding="utf-8") as f:
    f.write("# Versions des paquets internes par projet\n\n")
    f.write("<!-- Fichier généré par tools/update-catalog. Ne pas modifier à la main. -->\n\n")
    f.write("Avant d\x27utiliser un paquet interne dans un projet, vérifie ici la version que ce projet référence.\n\n")
    f.write("| Projet | Paquet | Version | Référence |\n| --- | --- | --- | --- |\n")
    for r in sorted(rows):
        f.write(f"| {r[0]} | `{r[1]}` | {r[2]} | {r[3]} |\n")
for pid, ver in sorted(packages):
    print(os.path.join(cache, pid, ver, f"{pid}.{ver}.nupkg"))
' "$PREFIX" "$CACHE" "$OUT")

if [ "${#FILES[@]}" -eq 0 ]; then
  echo "Aucun paquet commençant par '$PREFIX' dans $SOLUTION." >&2
  exit 1
fi

DI_ARGS=()
if [ -n "$DI_OUT" ]; then mkdir -p "$DI_OUT"; DI_ARGS=(--di-out "$DI_OUT"); fi
dotnet run --project "$SCRIPT_DIR/NugetCatalog" -c Release -- "${FILES[@]}" --out "$OUT" "${DI_ARGS[@]}"
echo "Correspondance projets/versions -> $OUT/PROJETS.md"
