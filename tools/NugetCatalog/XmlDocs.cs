using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NugetCatalog;

/// <summary>Documentation d'un membre, extraite des commentaires /// (fichier .xml livré avec la DLL).</summary>
public sealed record MemberDoc(string? Summary, string? Example);

/// <summary>Accès aux commentaires XML d'une assembly, par identifiant de documentation (T:, M:, P:, F:).</summary>
public sealed partial class XmlDocs
{
    public static readonly XmlDocs Empty = new(new Dictionary<string, XElement>());

    private readonly Dictionary<string, XElement> _members;

    private XmlDocs(Dictionary<string, XElement> members) => _members = members;

    public static XmlDocs Load(Stream stream)
    {
        var doc = XDocument.Load(stream);
        var members = doc.Descendants("member")
            .Where(m => m.Attribute("name") is not null)
            .GroupBy(m => (string)m.Attribute("name")!)
            .ToDictionary(g => g.Key, g => g.First());
        return new XmlDocs(members);
    }

    /// <summary>Documentation d'un type, d'une propriété ou d'un champ (identifiant exact).</summary>
    public MemberDoc? Get(string id) => _members.TryGetValue(id, out var e) ? ToDoc(e) : null;

    /// <summary>
    /// Documentation d'une méthode : recherche par préfixe (type + nom), puis par nombre de paramètres
    /// pour départager les surcharges. Suffisant pour un catalogue lisible.
    /// </summary>
    public MemberDoc? GetMethod(string prefix, IReadOnlyList<string> parameterTypes)
    {
        if (parameterTypes.Count == 0 && _members.TryGetValue(prefix, out var exact)) return ToDoc(exact);

        // Surcharges : même nombre de paramètres, puis le plus de noms de types identiques
        // ("System.Linq.IQueryable{``0}" correspond à "IQueryable<T>").
        var ours = parameterTypes.Select(SimpleName).ToList();
        var best = _members
            .Where(kv => kv.Key.StartsWith(prefix + "(", StringComparison.Ordinal))
            .Select(kv => (kv.Value, docParams: SplitParameters(kv.Key[prefix.Length..])))
            .Where(c => c.docParams.Count == ours.Count)
            .OrderByDescending(c => c.docParams.Select(SimpleName).Zip(ours).Count(z => z.First == z.Second))
            .FirstOrDefault();
        return best.Value is null ? null : ToDoc(best.Value);
    }

    private static List<string> SplitParameters(string parameterList)
    {
        var inner = parameterList.Trim('(', ')');
        var result = new List<string>();
        if (inner.Length == 0) return result;
        int depth = 0, start = 0;
        for (var i = 0; i < inner.Length; i++)
        {
            var c = inner[i];
            if (c is '{' or '[' or '(') depth++;
            else if (c is '}' or ']' or ')') depth--;
            else if (c == ',' && depth == 0) { result.Add(inner[start..i]); start = i + 1; }
        }
        result.Add(inner[start..]);
        return result;
    }

    // "System.Linq.IQueryable{``0}" -> "IQueryable" ; "this IQueryable<T>" -> "IQueryable" ; "int" -> "int"
    private static string SimpleName(string type)
    {
        type = type.Replace("this ", "").Replace("params ", "").Replace("ref ", "").Replace("out ", "").Trim();
        var cut = type.IndexOfAny(['{', '<', '[', '@']);
        if (cut >= 0) type = type[..cut];
        type = type.Split('.').Last().TrimEnd('?');
        return type switch
        {
            "Int32" => "int", "String" => "string", "Boolean" => "bool", "Int64" => "long", "Double" => "double",
            "Object" => "object", "Decimal" => "decimal", "Single" => "float", "Byte" => "byte", "Char" => "char",
            _ => type
        };
    }

    private static MemberDoc ToDoc(XElement member)
    {
        var summary = member.Element("summary") is { } s ? Render(s) : null;
        var example = member.Element("example") is { } ex
            ? (ex.Element("code") is { } code ? Dedent(code.Value) : Render(ex))
            : null;
        return new MemberDoc(string.IsNullOrWhiteSpace(summary) ? null : summary, string.IsNullOrWhiteSpace(example) ? null : example);
    }

    // Transforme le contenu XML (<see cref>, <c>, <paramref>…) en texte Markdown sur une ligne.
    private static string Render(XElement element)
    {
        var sb = new StringBuilder();
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    sb.Append(text.Value);
                    break;
                case XElement e when e.Name.LocalName is "see" or "seealso":
                    var target = (string?)e.Attribute("langword") ?? ShortName((string?)e.Attribute("cref") ?? e.Value);
                    sb.Append('`').Append(string.IsNullOrEmpty(e.Value) ? target : e.Value).Append('`');
                    break;
                case XElement e when e.Name.LocalName is "paramref" or "typeparamref":
                    sb.Append('`').Append((string?)e.Attribute("name")).Append('`');
                    break;
                case XElement e when e.Name.LocalName == "c":
                    sb.Append('`').Append(e.Value).Append('`');
                    break;
                case XElement e:
                    sb.Append(' ').Append(Render(e)).Append(' ');
                    break;
            }
        }
        return Spaces().Replace(sb.ToString(), " ").Trim();
    }

    // "M:Noventra.Core.Results.Result`1.Map``1(System.Func{`0,``0})" -> "Map"
    private static string ShortName(string cref)
    {
        var name = cref.Contains(':') ? cref[(cref.IndexOf(':') + 1)..] : cref;
        if (name.IndexOf('(') is var p and >= 0) name = name[..p];
        name = name.Split('.').Last();
        // Types génériques : "Result`1" -> "Result<T>"
        var arity = Arity().Match(name);
        if (arity.Success && !arity.Value.StartsWith("``") && int.TryParse(arity.Value.TrimStart('`'), out var n))
            return Arity().Replace(name, n == 1 ? "<T>" : "<" + string.Join(", ", Enumerable.Range(1, n).Select(i => "T" + i)) + ">");
        return Arity().Replace(name, "");
    }

    private static string Dedent(string code)
    {
        var lines = code.Replace("\r\n", "\n").Split('\n').ToList();
        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[0])) lines.RemoveAt(0);
        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1])) lines.RemoveAt(lines.Count - 1);
        var indent = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join('\n', lines.Select(l => l.Length >= indent ? l[indent..] : l.TrimStart()));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"`+\d+")]
    private static partial Regex Arity();
}
