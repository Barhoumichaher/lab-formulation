using System.Text;

namespace NugetCatalog;

/// <summary>Écrit le catalogue Markdown d'un paquet et l'index de tous les paquets.</summary>
public static class CatalogWriter
{
    private static readonly string[] CategoryOrder =
        [AssemblyReader.EnumValues, AssemblyReader.Constructors, AssemblyReader.Properties, AssemblyReader.Fields, AssemblyReader.Methods];

    public static string WritePackage(PackageInfo p)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {p.Id} {p.Version}");
        sb.AppendLine();
        sb.AppendLine("<!-- Fichier généré par tools/NugetCatalog. Ne pas modifier à la main : relancer le générateur. -->");
        sb.AppendLine();
        if (p.Description.Length > 0) sb.AppendLine($"> {p.Description}").AppendLine();

        sb.AppendLine($"- **Installation** : `<PackageReference Include=\"{p.Id}\" Version=\"{p.Version}\" />`");
        if (p.Dependencies.Count > 0)
            sb.AppendLine($"- **Dépendances installées automatiquement** : {string.Join(", ", p.Dependencies.Select(d => $"`{d.Id}` ({FormatRange(d.Version)})"))}");
        if (p.FrameworkReferences.Count > 0)
            sb.AppendLine($"- **Framework requis** : {string.Join(", ", p.FrameworkReferences.Select(f => $"`{f}`"))}");
        if (p.TargetFramework is not null)
            sb.AppendLine($"- **Framework cible lu** : `{p.TargetFramework}`");
        var namespaces = p.Types.Select(t => t.Namespace).Distinct().ToList();
        if (namespaces.Count > 0)
            sb.AppendLine($"- **Espaces de noms** : {string.Join(", ", namespaces.Select(n => $"`{n}`"))}");
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(p.Readme))
        {
            sb.AppendLine("## Guide d'utilisation (README du paquet)");
            sb.AppendLine();
            sb.AppendLine(DemoteHeadings(StripFirstTitle(p.Readme), 2).Trim());
            sb.AppendLine();
        }

        if (p.Types.Count == 0)
        {
            sb.AppendLine("_Aucun type public trouvé (paquet sans DLL, ou méta-paquet)._");
            return sb.ToString();
        }

        sb.AppendLine("## Référence de l'API publique");
        sb.AppendLine();
        foreach (var group in p.Types.GroupBy(t => t.Namespace))
        {
            sb.AppendLine($"### Espace de noms `{group.Key}`");
            sb.AppendLine();
            foreach (var type in group) WriteType(sb, type);
        }

        return sb.ToString();
    }

    public static string WriteIndex(IReadOnlyList<PackageInfo> packages, Func<PackageInfo, string> fileName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Paquets NuGet internes : index");
        sb.AppendLine();
        sb.AppendLine("<!-- Fichier généré par tools/NugetCatalog. Ne pas modifier à la main : relancer le générateur. -->");
        sb.AppendLine();
        sb.AppendLine($"Catalogue généré à partir de {packages.Count} paquet(s). Chaque fichier décrit l'API publique d'un paquet : lis le fichier du paquet concerné avant d'écrire du code technique.");
        sb.AppendLine("Pour configurer une application (`Program.cs` : services, clients d'API, middlewares, endpoints), lis INJECTION-DEPENDANCES.md.");
        sb.AppendLine("Si un paquet apparaît en plusieurs versions, utilise le fichier de la version référencée par le `.csproj` du projet sur lequel tu travailles (voir PROJETS.md s'il existe).");
        sb.AppendLine();
        sb.AppendLine("| Paquet | Version | À quoi il sert | Fichier |");
        sb.AppendLine("| --- | --- | --- | --- |");
        foreach (var p in packages)
            sb.AppendLine($"| `{p.Id}` | {p.Version} | {Escape(p.Description)} | [{fileName(p)}]({fileName(p)}) |");
        sb.AppendLine();

        // Endpoints des API internes appelés par les clients NSwag : permet de retrouver la méthode à partir de la route.
        var endpoints = packages
            .SelectMany(p => p.Types.Where(t => t.Kind.StartsWith("client d'API"))
                .SelectMany(t => t.Members.Where(m => m.Route is not null)
                    .Select(m => (p, t, m))))
            .ToList();
        if (endpoints.Count > 0)
        {
            sb.AppendLine("## Endpoints des API internes (clients NSwag)");
            sb.AppendLine();
            sb.AppendLine("Pour appeler un de ces endpoints, utilise la méthode du client indiquée. N'écris pas d'appel HttpClient à la main et ne recrée pas les DTO.");
            sb.AppendLine();
            sb.AppendLine("| Endpoint | Méthode du client | Paquet | Rôle |");
            sb.AppendLine("| --- | --- | --- | --- |");
            foreach (var (p, t, m) in endpoints)
            {
                var method = MethodName(m.Signature);
                sb.AppendLine($"| `{m.Route}` | `{t.DisplayName}.{method}` | `{p.Id}` {p.Version} | {Escape(FirstSentence(m.Doc?.Summary))} |");
            }
            sb.AppendLine();
        }

        sb.AppendLine("## Tous les types publics");
        sb.AppendLine();
        sb.AppendLine("| Type | Nature | Paquet | Rôle |");
        sb.AppendLine("| --- | --- | --- | --- |");
        foreach (var p in packages.GroupBy(x => x.Id).Select(g => g.First())) // version la plus récente de chaque paquet
            foreach (var t in p.Types)
                sb.AppendLine($"| `{t.FullName}` | {t.Kind} | `{p.Id}` | {Escape(FirstSentence(t.Doc?.Summary))} |");
        return sb.ToString();
    }

    // Types étendus par les méthodes de démarrage, regroupés par étape de Program.cs.
    private static readonly (string Step, string Where, string[] Types)[] StartupSteps =
    [
        ("Configuration", "`builder.Configuration`", ["IConfigurationBuilder", "IConfigurationManager", "ConfigurationManager"]),
        ("Hôte", "`builder` (avant `Build()`)", ["IHostApplicationBuilder", "WebApplicationBuilder", "IHostBuilder", "IWebHostBuilder"]),
        ("Services", "`builder.Services` (avant `Build()`)", ["IServiceCollection"]),
        ("Suite d'un enregistrement", "chaînée après une méthode `Add…` qui renvoie ce type", [
            "IHttpClientBuilder", "AuthenticationBuilder", "AuthorizationBuilder", "IHealthChecksBuilder", "IMvcBuilder",
            "IMvcCoreBuilder", "OptionsBuilder", "ISignalRServerBuilder", "IOpenTelemetryBuilder"]),
        ("Pipeline (middlewares)", "`app` (après `Build()`)", ["IApplicationBuilder", "WebApplication", "IHost"]),
        ("Endpoints", "`app` ou un groupe de routes", ["IEndpointRouteBuilder", "RouteGroupBuilder", "RouteHandlerBuilder", "IEndpointConventionBuilder"]),
    ];

    /// <summary>Type étendu par une méthode d'extension (« this X »), sans espace de noms ni arguments génériques.</summary>
    public static string? ExtendedType(MemberInfo m)
    {
        var start = m.Signature.IndexOf("(this ", StringComparison.Ordinal);
        if (start < 0) return null;
        var rest = m.Signature[(start + 6)..];
        var depth = 0;
        var end = 0;
        for (; end < rest.Length; end++)
        {
            if (rest[end] == '<') depth++;
            else if (rest[end] == '>') depth--;
            else if (rest[end] == ' ' && depth == 0) break;
        }
        return rest[..end].Split('<')[0].Split('.').Last();
    }

    /// <summary>Méthodes de démarrage (injection de dépendances, middlewares, endpoints) de tous les paquets.</summary>
    public static IReadOnlyList<(string Step, PackageInfo Package, TypeInfo Type, MemberInfo Member)> StartupMethods(IReadOnlyList<PackageInfo> packages) =>
        packages
            .SelectMany(p => p.Types.SelectMany(t => t.Members
                .Where(m => m.Category == AssemblyReader.Methods)
                .Select(m => (p, t, m, ext: ExtendedType(m)))))
            .Select(x => (x.p, x.t, x.m, step: StartupSteps.FirstOrDefault(s => s.Types.Contains(x.ext)).Step))
            .Where(x => x.step is not null)
            .Select(x => (x.step!, x.p, x.t, x.m))
            .ToList();

    public static string WriteDependencyInjection(IReadOnlyList<PackageInfo> packages, Func<PackageInfo, string> fileName)
    {
        var all = StartupMethods(packages);
        var sb = new StringBuilder();
        sb.AppendLine("# Démarrage d'une application : méthodes fournies par les paquets internes");
        sb.AppendLine();
        sb.AppendLine("<!-- Fichier généré par tools/NugetCatalog. Ne pas modifier à la main : relancer le générateur. -->");
        sb.AppendLine();
        sb.AppendLine("Ces méthodes enregistrent des services, des clients d'API, des middlewares ou des endpoints.");
        sb.AppendLine("Dans `Program.cs`, utilise-les au lieu d'enregistrer les mêmes services à la main (`AddScoped`, `AddHttpClient`, `AddAuthentication`…).");
        sb.AppendLine("Les paramètres et leurs valeurs par défaut sont ceux de la version du paquet indiquée. Le détail du paquet est dans son fichier de catalogue.");
        sb.AppendLine();
        if (all.Count == 0)
        {
            sb.AppendLine("_Aucune méthode de démarrage trouvée dans les paquets internes._");
            return sb.ToString();
        }

        foreach (var (step, where, _) in StartupSteps)
        {
            var items = all.Where(x => x.Step == step).ToList();
            if (items.Count == 0) continue;
            sb.AppendLine($"## {step} : {where}");
            sb.AppendLine();
            sb.AppendLine("| Méthode | Signature | Paquet | Rôle |");
            sb.AppendLine("| --- | --- | --- | --- |");
            foreach (var (_, p, t, m) in items)
            {
                var name = MethodName(m.Signature);
                var signature = m.Signature.Replace("public static ", "");
                sb.AppendLine($"| `{name}` | `{Escape(signature)}` | `{p.Id}` {p.Version} ([fichier]({fileName(p)})) | {Escape(FirstSentence(m.Doc?.Summary))} |");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static void WriteType(StringBuilder sb, TypeInfo type)
    {
        sb.AppendLine($"#### `{type.DisplayName}` ({type.Kind})");
        sb.AppendLine();
        if (type.Doc?.Summary is { } summary) sb.AppendLine(summary).AppendLine();
        if (type.Doc?.Example is { } example) AppendCode(sb, example);

        foreach (var category in CategoryOrder)
        {
            var members = type.Members.Where(m => m.Category == category).ToList();
            if (members.Count == 0) continue;

            sb.AppendLine($"**{category}**");
            sb.AppendLine();
            foreach (var m in members)
            {
                var line = $"- `{m.Signature}`";
                if (m.Route is not null) line += $" → **`{m.Route}`**";
                if (m.Doc?.Summary is { } s) line += $" : {s}";
                sb.AppendLine(line);
                if (m.Doc?.Example is { } ex)
                {
                    sb.AppendLine();
                    AppendCode(sb, ex, indent: "  ");
                }
            }
            sb.AppendLine();
        }
    }

    private static void AppendCode(StringBuilder sb, string code, string indent = "")
    {
        sb.AppendLine($"{indent}```csharp");
        foreach (var line in code.Split('\n')) sb.AppendLine(indent + line);
        sb.AppendLine($"{indent}```");
        sb.AppendLine();
    }

    private static string FormatRange(string version) =>
        version.Length == 0 ? "toutes versions"
        : version.StartsWith('[') || version.StartsWith('(') ? version
        : $">= {version}";

    // Le titre "# Nom" du README fait doublon avec celui du catalogue.
    private static string StripFirstTitle(string readme)
    {
        var lines = readme.Replace("\r\n", "\n").Split('\n').ToList();
        var first = lines.FindIndex(l => l.Trim().Length > 0);
        if (first >= 0 && lines[first].StartsWith("# ")) lines.RemoveAt(first);
        return string.Join('\n', lines);
    }

    // Décale les titres Markdown du README (hors blocs de code) pour les ranger sous la section du catalogue.
    private static string DemoteHeadings(string markdown, int levels)
    {
        var inFence = false;
        var prefix = new string('#', levels);
        return string.Join('\n', markdown.Split('\n').Select(line =>
        {
            if (line.TrimStart().StartsWith("```")) inFence = !inFence;
            return !inFence && line.StartsWith('#') ? prefix + line : line;
        }));
    }

    /// <summary>Nom d'une méthode à partir de sa signature, arguments génériques compris (« Add<T, U> »).</summary>
    public static string MethodName(string signature)
    {
        var head = signature.Split('(')[0];
        var depth = 0;
        for (var i = head.Length - 1; i >= 0; i--)
        {
            if (head[i] == '>') depth++;
            else if (head[i] == '<') depth--;
            else if (head[i] == ' ' && depth == 0) return head[(i + 1)..];
        }
        return head;
    }

    private static string FirstSentence(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var end = text.IndexOf(". ", StringComparison.Ordinal);
        return end > 0 ? text[..(end + 1)] : text;
    }

    private static string Escape(string text) => text.Replace("|", "\\|");
}
