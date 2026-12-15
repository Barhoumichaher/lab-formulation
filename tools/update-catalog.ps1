<#
.SYNOPSIS
  Régénère le catalogue des paquets NuGet internes utilisés par une solution, pour le skill Copilot.

.DESCRIPTION
  1. Liste les paquets (directs et transitifs) de la solution avec "dotnet list package".
  2. Garde ceux dont l'identifiant commence par le préfixe donné (tes paquets internes).
  3. Retrouve leur .nupkg dans le cache NuGet local (~/.nuget/packages).
  4. Lance le générateur NugetCatalog, qui écrit un fichier Markdown par paquet (et par version
     si plusieurs versions sont utilisées) + INDEX.md.
  5. Écrit PROJETS.md : quelle version de chaque paquet chaque projet utilise.

  La solution doit avoir été restaurée (dotnet restore) avant.
  Aucun serveur, aucun MCP : le résultat est un ensemble de fichiers texte à commiter.

.EXAMPLE
  .\tools\update-catalog.ps1 -Solution consumer-api\Demo.slnx -Prefix "Noventra." -Out consumer-api\.github\skills\nuget-internes\references

.EXAMPLE
  .\tools\update-catalog.ps1 -Solution consumer-api\Demo.slnx -Prefix "Noventra." -Out consumer-api\.github\skills\nuget-internes\references -DiOut consumer-api\.github\skills\demarrage-di\references
#>
param(
    [Parameter(Mandatory)] [string] $Solution,
    [string] $Prefix = "Noventra.",
    [string] $Out = ".github/skills/nuget-internes/references",
    # Facultatif : dossier où écrire INJECTION-DEPENDANCES.md (références du skill de démarrage).
    [string] $DiOut = ""
)
$ErrorActionPreference = "Stop"

$json = dotnet list $Solution package --include-transitive --format json | ConvertFrom-Json
$cache = ((dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', '').Trim()

# Paquets internes par projet
$usages = foreach ($project in $json.projects) {
    foreach ($fw in $project.frameworks) {
        foreach ($p in @($fw.topLevelPackages) + @($fw.transitivePackages)) {
            if ($p -and $p.id -like "$Prefix*") {
                [pscustomobject]@{
                    Projet  = [IO.Path]::GetFileNameWithoutExtension($project.path)
                    Paquet  = $p.id
                    Version = $p.resolvedVersion
                    Direct  = [bool]($fw.topLevelPackages | Where-Object { $_.id -eq $p.id })
                }
            }
        }
    }
}

if (-not $usages) { throw "Aucun paquet commençant par '$Prefix' dans $Solution." }

$packages = $usages | Sort-Object Paquet, Version -Unique
$files = foreach ($p in $packages) {
    $id = $p.Paquet.ToLowerInvariant()
    $path = Join-Path $cache "$id/$($p.Version)/$id.$($p.Version).nupkg"
    if (-not (Test-Path $path)) { throw "Introuvable dans le cache : $path (lance dotnet restore)" }
    $path
}

Write-Host "Paquets internes trouvés : $(($packages | ForEach-Object { "$($_.Paquet) $($_.Version)" }) -join ', ')"
New-Item -ItemType Directory -Force -Path $Out | Out-Null
Remove-Item "$Out/*.md" -Force -ErrorAction SilentlyContinue
$diArgs = @()
if ($DiOut) { New-Item -ItemType Directory -Force -Path $DiOut | Out-Null; $diArgs = @("--di-out", $DiOut) }
dotnet run --project (Join-Path $PSScriptRoot "NugetCatalog") -c Release -- @files --out $Out @diArgs
if ($LASTEXITCODE -ne 0) { throw "Le générateur a échoué (code $LASTEXITCODE)." }

# PROJETS.md : correspondance projet -> version, pour que Copilot lise le bon fichier
$lines = @(
    "# Versions des paquets internes par projet",
    "",
    "<!-- Fichier généré par tools/update-catalog. Ne pas modifier à la main. -->",
    "",
    "Avant d'utiliser un paquet interne dans un projet, vérifie ici la version que ce projet référence.",
    "",
    "| Projet | Paquet | Version | Référence |",
    "| --- | --- | --- | --- |"
)
foreach ($u in ($usages | Sort-Object Projet, Paquet -Unique)) {
    $ref = if ($u.Direct) { "directe" } else { "transitive" }
    $lines += "| $($u.Projet) | ``$($u.Paquet)`` | $($u.Version) | $ref |"
}
# UTF-8 sans BOM et fins de ligne LF : fichier identique sous Windows PowerShell 5.1, PowerShell 7 et dans la CI Linux.
[IO.File]::WriteAllText((Join-Path (Resolve-Path $Out) "PROJETS.md"), (($lines -join "`n") + "`n"), (New-Object Text.UTF8Encoding $false))
Write-Host "Correspondance projets/versions -> $(Join-Path $Out 'PROJETS.md')"
