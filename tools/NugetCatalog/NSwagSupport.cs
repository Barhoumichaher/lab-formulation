using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace NugetCatalog;

/// <summary>Méthode HTTP et morceaux de route lus dans le code compilé d'une méthode de client NSwag.</summary>
public sealed record RouteInfo(string Verb, IReadOnlyList<string> Pieces, IReadOnlyList<string> StringsAfterRoute)
{
    /// <summary>
    /// Construit la route lisible, par exemple <c>GET api/produits/{sku}/stock</c> ou <c>GET api/produits?categorie={categorie}</c>.
    /// Les noms des paramètres de route sont ceux de la méthode, dans l'ordre.
    /// </summary>
    public string Format(IReadOnlyList<string> parameterNames)
    {
        var candidates = parameterNames.Where(p => p is not ("cancellationToken" or "body")).ToList();
        var query = candidates.Where(p => StringsAfterRoute.Contains(p)).ToList();
        var pathParams = new Queue<string>(candidates.Except(query));

        var route = new System.Text.StringBuilder();
        foreach (var piece in Pieces)
        {
            route.Append(piece);
            if (piece.EndsWith('/') && !piece.Contains('{'))
                route.Append('{').Append(pathParams.Count > 0 ? pathParams.Dequeue() : "…").Append('}');
        }
        if (query.Count > 0)
            route.Append('?').Append(string.Join("&", query.Select(q => $"{q}={{{q}}}")));
        return $"{Verb} {route}";
    }
}

/// <summary>
/// Reconnaissance du code généré par NSwag : attribut <c>[GeneratedCode("NSwag")]</c> sur les clients,
/// <c>[GeneratedCode("NJsonSchema")]</c> sur les DTO, et lecture des routes HTTP dans le code compilé.
/// </summary>
public static class NSwagSupport
{
    private static readonly HashSet<string> Verbs = ["GET", "POST", "PUT", "DELETE", "PATCH", "HEAD", "OPTIONS"];
    private static readonly string[] MediaTypePrefixes = ["application/", "text/", "multipart/", "image/", "audio/", "video/"];

    /// <summary>Membres techniques générés par NSwag, inutiles pour Copilot.</summary>
    public static readonly HashSet<string> NoiseMembers =
    [
        "ReadResponseAsString", "JsonSerializerSettings", "ReadObjectResponseAsync", "ConvertToString",
        "PrepareRequest", "ProcessResponse", "UpdateJsonSerializerSettings", "Initialize", "AdditionalProperties"
    ];

    /// <summary>Nom de l'outil indiqué dans l'attribut [GeneratedCode] du type (par exemple "NSwag"), ou null.</summary>
    public static string? GeneratedCodeTool(MetadataReader md, CustomAttributeHandleCollection attributes)
    {
        foreach (var h in attributes)
        {
            var ca = md.GetCustomAttribute(h);
            if (ca.Constructor.Kind != HandleKind.MemberReference) continue;
            var parent = md.GetMemberReference((MemberReferenceHandle)ca.Constructor).Parent;
            if (parent.Kind != HandleKind.TypeReference) continue;
            if (md.GetString(md.GetTypeReference((TypeReferenceHandle)parent).Name) != "GeneratedCodeAttribute") continue;

            var blob = md.GetBlobReader(ca.Value);
            if (blob.Length < 3 || blob.ReadUInt16() != 1) continue; // prologue des arguments d'attribut
            return blob.ReadSerializedString();
        }
        return null;
    }

    public static bool IsNSwag(string? tool) => tool is not null && (tool.StartsWith("NSwag") || tool.StartsWith("NJsonSchema"));

    /// <summary>
    /// Pour chaque méthode asynchrone d'un client NSwag, lit dans sa machine à états (le code réel d'une méthode async)
    /// les chaînes littérales : la méthode HTTP ("GET"…) puis les morceaux de route ("api/produits/", "/stock").
    /// </summary>
    public static Dictionary<string, RouteInfo> ReadRoutes(PEReader pe, MetadataReader md, TypeDefinition client)
    {
        var routes = new Dictionary<string, RouteInfo>();
        foreach (var nestedHandle in client.GetNestedTypes())
        {
            var nested = md.GetTypeDefinition(nestedHandle);
            var name = md.GetString(nested.Name);          // "<ProduitsAllAsync>d__12"
            if (!name.StartsWith('<') || !name.Contains(">d__")) continue;
            var methodName = name[1..name.IndexOf('>')];
            if (routes.ContainsKey(methodName)) continue;

            var moveNext = nested.GetMethods().Select(md.GetMethodDefinition)
                .FirstOrDefault(m => md.GetString(m.Name) == "MoveNext");
            if (moveNext.RelativeVirtualAddress == 0) continue;

            var strings = ReadStringLiterals(pe, md, moveNext.RelativeVirtualAddress);
            var route = Analyse(strings);
            if (route is not null) routes[methodName] = route;
        }
        return routes;
    }

    private static RouteInfo? Analyse(IReadOnlyList<string> strings)
    {
        var verbIndex = strings.ToList().FindIndex(s => Verbs.Contains(s));
        if (verbIndex < 0) return null;
        var verb = strings[verbIndex];

        // NSwag v14 construit l'URL APRÈS avoir fixé la méthode HTTP ; NSwag v13 la construit AVANT.
        return Collect(strings.Skip(verbIndex + 1), verb, requireSlash: false)
            ?? Collect(strings.Take(verbIndex), verb, requireSlash: true);
    }

    private static RouteInfo? Collect(IEnumerable<string> strings, string verb, bool requireSlash)
    {
        var pieces = new List<string>();
        var after = new List<string>();
        foreach (var raw in strings)
        {
            if (IsMediaType(raw) || raw.Length == 0 || raw is "=" or "&" or "?") continue;
            if (raw.StartsWith('{')) continue;               // "{id}" utilisé par Replace() dans NSwag v13
            if (raw.Contains(' ')) break;                    // messages d'erreur : fin de la construction de l'URL
            // NSwag v13 écrit "/api/produits/{sku}?" puis "categorie=" : on retire les séparateurs de requête.
            var s = raw.TrimEnd('?', '&', '=');
            if (pieces.Count == 0)
            {
                if (requireSlash && !s.Contains('/')) continue;
                pieces.Add(s);                               // début de la route
            }
            else if (s.StartsWith('/') || s.Contains('/')) pieces.Add(s);
            else after.Add(s);                               // noms de paramètres de requête
        }
        if (pieces.Count == 0) return null;
        pieces[0] = pieces[0].TrimStart('/');
        return new RouteInfo(verb, pieces, after);
    }

    private static bool IsMediaType(string s) => MediaTypePrefixes.Any(p => s.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    // Lecteur IL minimal : parcourt les instructions et récupère les opérandes de "ldstr".
    private static List<string> ReadStringLiterals(PEReader pe, MetadataReader md, int rva)
    {
        var result = new List<string>();
        var il = pe.GetMethodBody(rva).GetILReader();
        while (il.RemainingBytes > 0)
        {
            int code = il.ReadByte();
            OpCode op;
            if (code == 0xFE)
            {
                if (il.RemainingBytes == 0) break;
                op = TwoByte[il.ReadByte()];
            }
            else op = OneByte[code];

            if (op.OperandType == OperandType.InlineString)
            {
                var token = il.ReadInt32();
                var handle = MetadataTokens.UserStringHandle(token & 0x00FFFFFF);
                result.Add(md.GetUserString(handle));
                continue;
            }

            var size = op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => -1,
                _ => 4
            };
            if (size == -1)
            {
                var count = il.ReadInt32();
                size = 4 * count;
            }
            if (size > il.RemainingBytes) break;
            il.Offset += size;
        }
        return result;
    }

    private static readonly OpCode[] OneByte = new OpCode[256];
    private static readonly OpCode[] TwoByte = new OpCode[256];

    static NSwagSupport()
    {
        foreach (var field in typeof(OpCodes).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
        {
            if (field.GetValue(null) is not OpCode op) continue;
            var value = (ushort)op.Value;
            if (op.Size == 1) OneByte[value] = op;
            else TwoByte[value & 0xFF] = op;
        }
    }
}
