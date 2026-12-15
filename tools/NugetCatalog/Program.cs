// Générateur de catalogue d'API pour paquets NuGet internes.
//
// Utilisation :
//   dotnet run --project tools/NugetCatalog -- <dossier ou fichier .nupkg>... --out <dossier de sortie> [--di-out <dossier>]
//
// Exemples :
//   dotnet run --project tools/NugetCatalog -- local-feed --out consumer-api/.github/skills/nuget-internes/references
//   dotnet run --project tools/NugetCatalog -- ~/.nuget/packages/noventra.core/1.0.0 --out references
//
// Pour chaque paquet (la version la plus récente si plusieurs sont présentes), le générateur écrit
// <Id>.md : description, dépendances, README du paquet, puis la liste des types et membres publics
// avec leurs commentaires XML. Il écrit aussi INDEX.md, la table des paquets, et INJECTION-DEPENDANCES.md,
// la liste des méthodes de démarrage (AddXxx, UseXxx, MapXxx…) classées par étape de Program.cs.

using NugetCatalog;

var inputs = new List<string>();
string? outDir = null;
string? diOutDir = null;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] is "--out" or "-o" && i + 1 < args.Length) outDir = args[++i];
    else if (args[i] == "--di-out" && i + 1 < args.Length) diOutDir = args[++i];
    else inputs.Add(args[i]);
}

if (inputs.Count == 0 || outDir is null)
{
    Console.Error.WriteLine("Utilisation : NugetCatalog <dossier ou .nupkg>... --out <dossier de sortie>");
    return 1;
}

var files = inputs
    .SelectMany(p => Directory.Exists(p)
        ? Directory.GetFiles(p, "*.nupkg", SearchOption.AllDirectories)
        : File.Exists(p) ? [p] : throw new FileNotFoundException($"Introuvable : {p}"))
    .Where(f => !f.EndsWith(".snupkg", StringComparison.OrdinalIgnoreCase))
    .ToList();

if (files.Count == 0)
{
    Console.Error.WriteLine("Aucun fichier .nupkg trouvé.");
    return 1;
}

var packages = files
    .Select(PackageInfo.Read)
    .GroupBy(p => (p.Id.ToLowerInvariant(), p.Version))
    .Select(g => g.First())
    .OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
    .ThenByDescending(p => p.Version, VersionComparer.Instance)
    .ToList();

// Un seul fichier "<Id>.md" par paquet ; si plusieurs versions sont utilisées dans la solution
// (projets pas encore migrés), un fichier par version : "<Id>.<Version>.md".
var multiVersion = packages.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
    .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
string FileName(PackageInfo p) => multiVersion.Contains(p.Id) ? $"{p.Id}.{p.Version}.md" : $"{p.Id}.md";

Directory.CreateDirectory(outDir);
foreach (var package in packages)
{
    var path = Path.Combine(outDir, FileName(package));
    WriteLf(path, CatalogWriter.WritePackage(package));
    var routes = package.Types.Where(t => t.Kind.StartsWith("client d'API")).SelectMany(t => t.Members).Count(m => m.Route is not null);
    Console.WriteLine($"{package.Id} {package.Version} -> {path} ({package.Types.Count} types publics{(routes > 0 ? $", {routes} méthodes d'appel d'API" : "")})");
}

WriteLf(Path.Combine(outDir, "INDEX.md"), CatalogWriter.WriteIndex(packages, FileName));
Console.WriteLine($"Index -> {Path.Combine(outDir, "INDEX.md")}");

// Page des méthodes de démarrage (Add…, Use…, Map…), pour le skill d'injection de dépendances.
// Par défaut dans le même dossier ; avec --di-out, dans le dossier de références d'un autre skill.
var diDir = diOutDir ?? outDir;
Directory.CreateDirectory(diDir);
var diPath = Path.Combine(diDir, "INJECTION-DEPENDANCES.md");
var relative = Path.GetRelativePath(diDir, outDir).Replace('\\', '/');
string DiLink(PackageInfo p) => relative == "." ? FileName(p) : $"{relative}/{FileName(p)}";
WriteLf(diPath, CatalogWriter.WriteDependencyInjection(packages, DiLink));
Console.WriteLine($"Méthodes de démarrage -> {diPath} ({CatalogWriter.StartupMethods(packages).Count} méthodes)");
return 0;

// Fins de ligne LF et UTF-8 sans BOM : même fichier sous Windows et sous Linux (vérification en CI par git diff).
static void WriteLf(string path, string content) =>
    File.WriteAllText(path, content.Replace("\r\n", "\n"), new System.Text.UTF8Encoding(false));
