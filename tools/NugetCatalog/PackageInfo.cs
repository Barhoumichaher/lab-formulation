using System.IO.Compression;
using System.Xml.Linq;

namespace NugetCatalog;

/// <summary>Une dépendance déclarée dans le .nuspec.</summary>
public sealed record Dependency(string Id, string Version);

/// <summary>Contenu utile d'un paquet NuGet : métadonnées, README et API publique.</summary>
public sealed record PackageInfo(
    string Id,
    string Version,
    string Description,
    IReadOnlyList<Dependency> Dependencies,
    IReadOnlyList<string> FrameworkReferences,
    string? TargetFramework,
    string? Readme,
    IReadOnlyList<TypeInfo> Types)
{
    /// <summary>Lit un fichier .nupkg (une archive zip) sans rien exécuter.</summary>
    public static PackageInfo Read(string nupkgPath)
    {
        using var zip = ZipFile.OpenRead(nupkgPath);

        var nuspecEntry = zip.Entries.FirstOrDefault(e => !e.FullName.Contains('/') && e.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))
                          ?? throw new InvalidDataException($"Pas de .nuspec dans {nupkgPath}");
        XDocument nuspec;
        using (var s = nuspecEntry.Open()) nuspec = XDocument.Load(s);

        var metadata = nuspec.Root!.Elements().First(e => e.Name.LocalName == "metadata");
        string Meta(string name) => metadata.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() ?? "";

        var dependencies = metadata.Descendants().Where(e => e.Name.LocalName == "dependency")
            .Select(d => new Dependency((string?)d.Attribute("id") ?? "?", (string?)d.Attribute("version") ?? ""))
            .DistinctBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var frameworkRefs = metadata.Descendants().Where(e => e.Name.LocalName == "frameworkReference")
            .Select(f => (string?)f.Attribute("name") ?? "")
            .Where(n => n.Length > 0).Distinct().ToList();

        var readmeName = Meta("readme");
        var readmeEntry = zip.Entries.FirstOrDefault(e => readmeName.Length > 0 && e.FullName.Equals(readmeName.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase))
                          ?? zip.Entries.FirstOrDefault(e => e.FullName.Equals("README.md", StringComparison.OrdinalIgnoreCase));
        string? readme = null;
        if (readmeEntry is not null)
        {
            using var reader = new StreamReader(readmeEntry.Open());
            readme = reader.ReadToEnd();
        }

        // Choix du meilleur dossier lib/<framework>/ (le .NET le plus récent).
        var libGroups = zip.Entries
            .Where(e => e.FullName.StartsWith("lib/", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .GroupBy(e => e.FullName.Split('/')[1])
            .OrderByDescending(g => FrameworkScore(g.Key))
            .ToList();

        var best = libGroups.FirstOrDefault();
        var types = new List<TypeInfo>();
        if (best is not null)
        {
            foreach (var dll in best)
            {
                var xmlPath = dll.FullName[..^4] + ".xml";
                var xmlEntry = zip.Entries.FirstOrDefault(e => e.FullName.Equals(xmlPath, StringComparison.OrdinalIgnoreCase));
                XmlDocs docs;
                if (xmlEntry is null) docs = XmlDocs.Empty;
                else using (var xs = xmlEntry.Open()) docs = XmlDocs.Load(xs);

                using var dllStream = dll.Open();
                using var buffer = new MemoryStream();
                dllStream.CopyTo(buffer);
                buffer.Position = 0;
                types.AddRange(AssemblyReader.ReadPublicTypes(buffer, docs));
            }
        }

        return new PackageInfo(Meta("id"), Meta("version"), Meta("description"), dependencies, frameworkRefs,
            best?.Key, readme, types.OrderBy(t => t.Namespace).ThenBy(t => t.DisplayName).ToList());
    }

    // net10.0 > net8.0 > netstandard2.1 > net48
    private static double FrameworkScore(string tfm)
    {
        tfm = tfm.ToLowerInvariant();
        if (tfm.StartsWith("netstandard") && double.TryParse(tfm[11..], System.Globalization.CultureInfo.InvariantCulture, out var ns)) return 200 + ns;
        if (tfm.StartsWith("netcoreapp") && double.TryParse(tfm[10..], System.Globalization.CultureInfo.InvariantCulture, out var nc)) return 300 + nc;
        if (tfm.StartsWith("net") && tfm.Contains('.') && double.TryParse(tfm[3..].Split('-')[0], System.Globalization.CultureInfo.InvariantCulture, out var n)) return 300 + n;
        if (tfm.StartsWith("net")) return 100;
        return 0;
    }
}

/// <summary>Compare des versions NuGet : 1.10.0 &gt; 1.9.0, et 1.0.0 &gt; 1.0.0-beta.</summary>
public sealed class VersionComparer : IComparer<string>
{
    public static readonly VersionComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        static (Version core, string pre) Parse(string? v)
        {
            v ??= "0";
            var parts = v.Split('+')[0].Split('-', 2);
            var numbers = parts[0].Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).Concat([0, 0, 0]).Take(4).ToArray();
            return (new Version(numbers[0], numbers[1], numbers[2], numbers[3]), parts.Length > 1 ? parts[1] : "");
        }

        var (cx, px) = Parse(x);
        var (cy, py) = Parse(y);
        var c = cx.CompareTo(cy);
        if (c != 0) return c;
        if (px.Length == 0 && py.Length == 0) return 0;
        if (px.Length == 0) return 1;   // version stable > préversion
        if (py.Length == 0) return -1;
        return string.CompareOrdinal(px, py);
    }
}
