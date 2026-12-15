using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NugetCatalog;

/// <summary>Un membre public (ou protégé) d'un type.</summary>
public sealed record MemberInfo(string Category, string Signature, MemberDoc? Doc, string? Route = null);

/// <summary>Un type public d'un paquet.</summary>
public sealed record TypeInfo(string Namespace, string DisplayName, string Kind, MemberDoc? Doc, IReadOnlyList<MemberInfo> Members)
{
    public string FullName => string.IsNullOrEmpty(Namespace) ? DisplayName : $"{Namespace}.{DisplayName}";
}

/// <summary>
/// Lit l'API publique d'une DLL avec System.Reflection.Metadata : la DLL n'est ni chargée ni exécutée,
/// et ses dépendances n'ont pas besoin d'être présentes.
/// </summary>
public static class AssemblyReader
{
    public const string Constructors = "Constructeurs";
    public const string Properties = "Propriétés";
    public const string Fields = "Constantes et champs";
    public const string Methods = "Méthodes";
    public const string EnumValues = "Valeurs";

    private static readonly string[] CallerAttributes =
        ["CallerArgumentExpressionAttribute", "CallerMemberNameAttribute", "CallerFilePathAttribute", "CallerLineNumberAttribute"];

    private static readonly HashSet<string> HiddenMethods = ["Equals", "GetHashCode", "ToString", "Deconstruct", "PrintMembers", "<Clone>$"];

    public static IEnumerable<TypeInfo> ReadPublicTypes(Stream dll, XmlDocs docs)
    {
        using var pe = new PEReader(dll);
        if (!pe.HasMetadata) yield break;
        var md = pe.GetMetadataReader();
        var enums = ReadEnumValues(md);

        // Routes HTTP des clients NSwag, indexées par nom de client ("CatalogueClient").
        var nswagRoutes = new Dictionary<string, Dictionary<string, RouteInfo>>();
        foreach (var h in md.TypeDefinitions)
        {
            var t = md.GetTypeDefinition(h);
            if (NSwagSupport.GeneratedCodeTool(md, t.GetCustomAttributes()) is { } tool && tool.StartsWith("NSwag") &&
                (t.Attributes & TypeAttributes.Interface) == 0)
                nswagRoutes[md.GetString(t.Name)] = NSwagSupport.ReadRoutes(pe, md, t);
        }

        foreach (var handle in md.TypeDefinitions)
        {
            var td = md.GetTypeDefinition(handle);
            var rawName = md.GetString(td.Name);
            if (rawName.StartsWith('<') || !IsVisible(md, td)) continue;

            // Types imbriqués techniques des clients NSwag (ObjectResponseResult…) : ignorés.
            if (!td.GetDeclaringType().IsNil &&
                NSwagSupport.IsNSwag(NSwagSupport.GeneratedCodeTool(md, md.GetTypeDefinition(td.GetDeclaringType()).GetCustomAttributes())))
                continue;

            var generator = NSwagSupport.GeneratedCodeTool(md, td.GetCustomAttributes());
            var isNSwag = NSwagSupport.IsNSwag(generator);
            var clientName = (td.Attributes & TypeAttributes.Interface) != 0 && rawName.StartsWith('I') ? rawName[1..] : rawName;
            var routes = nswagRoutes.GetValueOrDefault(clientName);

            var typeParams = td.GetGenericParameters().Select(h => md.GetString(md.GetGenericParameter(h).Name)).ToImmutableArray();
            var context = new GenericContext(typeParams, []);
            var provider = new TypeNameProvider();
            var docId = DocName(md, handle);
            var kind = isNSwag ? NSwagKind(md, td, rawName, generator!) : KindOf(md, td);
            var isSealed = (td.Attributes & TypeAttributes.Sealed) != 0;
            var members = new List<MemberInfo>();

            if (kind == "énumération")
            {
                foreach (var fh in td.GetFields())
                {
                    var f = md.GetFieldDefinition(fh);
                    var name = md.GetString(f.Name);
                    if (name == "value__") continue;
                    members.Add(new MemberInfo(EnumValues, name, docs.Get($"F:{docId}.{name}")));
                }
            }
            else
            {
                ReadFields(md, td, docId, context, isSealed, docs, members);
                ReadProperties(md, td, docId, context, isSealed, docs, members);
                ReadMethods(md, td, docId, typeParams, isSealed, kind, docs, enums, members, routes);
                if (isNSwag) CleanNSwagMembers(members);
            }

            yield return new TypeInfo(
                Namespace: NamespaceOf(md, td),
                DisplayName: DisplayName(md, handle) + (typeParams.Length > 0 ? $"<{string.Join(", ", typeParams)}>" : ""),
                Kind: kind,
                Doc: docs.Get($"T:{docId}"),
                Members: members);
        }
    }

    // ---------- Membres ----------

    private static void ReadFields(MetadataReader md, TypeDefinition td, string docId, GenericContext ctx, bool isSealed, XmlDocs docs, List<MemberInfo> members)
    {
        foreach (var fh in td.GetFields())
        {
            var f = md.GetFieldDefinition(fh);
            var access = Access(f.Attributes, isSealed);
            var name = md.GetString(f.Name);
            if (access is null || name.Contains('<')) continue;

            var type = f.DecodeSignature(new TypeNameProvider(), ctx);
            var isConst = (f.Attributes & FieldAttributes.Literal) != 0;
            var isStatic = (f.Attributes & FieldAttributes.Static) != 0;
            var isReadOnly = (f.Attributes & FieldAttributes.InitOnly) != 0;

            var signature = isConst
                ? $"{access} const {type} {name} = {FormatConstant(md, f.GetDefaultValue())}"
                : $"{access} {(isStatic ? "static " : "")}{(isReadOnly ? "readonly " : "")}{type} {name}";
            members.Add(new MemberInfo(Fields, signature, docs.Get($"F:{docId}.{name}")));
        }
    }

    private static void ReadProperties(MetadataReader md, TypeDefinition td, string docId, GenericContext ctx, bool isSealed, XmlDocs docs, List<MemberInfo> members)
    {
        foreach (var ph in td.GetProperties())
        {
            var p = md.GetPropertyDefinition(ph);
            var name = md.GetString(p.Name);
            if (name == "EqualityContract" || name.Contains('<')) continue;

            var accessors = p.GetAccessors();
            string? getAccess = accessors.Getter.IsNil ? null : Access(md.GetMethodDefinition(accessors.Getter).Attributes, isSealed);
            string? setAccess = accessors.Setter.IsNil ? null : Access(md.GetMethodDefinition(accessors.Setter).Attributes, isSealed);
            var access = getAccess ?? setAccess;
            if (access is null) continue;

            var provider = new TypeNameProvider();
            var type = p.DecodeSignature(provider, ctx).ReturnType;
            var isStatic = !accessors.Getter.IsNil && (md.GetMethodDefinition(accessors.Getter).Attributes & MethodAttributes.Static) != 0;

            var parts = new List<string>();
            if (getAccess is not null) parts.Add("get;");
            if (setAccess is not null)
            {
                var setter = md.GetMethodDefinition(accessors.Setter);
                var isInit = setter.DecodeSignature(provider, ctx).ReturnType.StartsWith(TypeNameProvider.InitMarker, StringComparison.Ordinal);
                parts.Add((setAccess != getAccess && getAccess is not null ? setAccess + " " : "") + (isInit ? "init;" : "set;"));
            }

            members.Add(new MemberInfo(Properties, $"{access} {(isStatic ? "static " : "")}{type} {name} {{ {string.Join(' ', parts)} }}", docs.Get($"P:{docId}.{name}")));
        }
    }

    private static void ReadMethods(MetadataReader md, TypeDefinition td, string docId, ImmutableArray<string> typeParams,
        bool isSealed, string kind, XmlDocs docs, Dictionary<string, Dictionary<long, string>> enums, List<MemberInfo> members,
        Dictionary<string, RouteInfo>? routes)
    {
        var typeDisplay = md.GetString(td.Name).Split('`')[0];

        foreach (var mh in td.GetMethods())
        {
            var m = md.GetMethodDefinition(mh);
            var name = md.GetString(m.Name);
            var access = Access(m.Attributes, isSealed);
            if (access is null) continue;

            var isCtor = name == ".ctor";
            if (name == ".cctor" || (!isCtor && (m.Attributes & MethodAttributes.SpecialName) != 0)) continue; // accesseurs, opérateurs
            if (name.Contains('<') || HiddenMethods.Contains(name)) continue;

            var methodParams = m.GetGenericParameters().Select(h => md.GetString(md.GetGenericParameter(h).Name)).ToImmutableArray();
            var ctx = new GenericContext(typeParams, methodParams);
            var sig = m.DecodeSignature(new TypeNameProvider(), ctx);

            var parameters = m.GetParameters().Select(h => md.GetParameter(h)).Where(p => p.SequenceNumber > 0)
                .ToDictionary(p => p.SequenceNumber);
            var isExtension = HasAttribute(md, m.GetCustomAttributes(), "ExtensionAttribute");

            var paramTexts = new List<string>();
            var paramNames = new List<string>();
            for (var i = 0; i < sig.ParameterTypes.Length; i++)
            {
                var type = sig.ParameterTypes[i];
                var pname = $"arg{i}";
                var suffix = "";
                if (parameters.TryGetValue(i + 1, out var p))
                {
                    pname = md.GetString(p.Name);
                    if ((p.Attributes & ParameterAttributes.Out) != 0 && type.StartsWith("ref ")) type = "out " + type[4..];
                    if ((p.Attributes & ParameterAttributes.HasDefault) != 0)
                        suffix = " = " + FormatDefault(md, p.GetDefaultValue(), type, enums);
                    else if ((p.Attributes & ParameterAttributes.Optional) != 0)
                        suffix = " = default";
                    if (HasAttribute(md, p.GetCustomAttributes(), "ParamArrayAttribute")) type = "params " + type;
                    if (CallerAttributes.Any(a => HasAttribute(md, p.GetCustomAttributes(), a))) suffix += " /* rempli automatiquement, ne pas passer */";
                }
                paramTexts.Add($"{(i == 0 && isExtension ? "this " : "")}{type} {pname}{suffix}");
                paramNames.Add(pname);
            }

            var isStatic = (m.Attributes & MethodAttributes.Static) != 0;
            var isInterface = kind.StartsWith("interface");
            var isAbstract = (m.Attributes & MethodAttributes.Abstract) != 0 && !isInterface;
            var generic = methodParams.Length > 0 ? $"<{string.Join(", ", methodParams)}>" : "";
            var signature = isCtor
                ? $"{access} {typeDisplay}({string.Join(", ", paramTexts)})"
                : $"{(isInterface ? "" : access + " ")}{(isStatic ? "static " : "")}{(isAbstract ? "abstract " : "")}{sig.ReturnType} {name}{generic}({string.Join(", ", paramTexts)})";

            var docName = isCtor ? "#ctor" : name + (methodParams.Length > 0 ? $"``{methodParams.Length}" : "");
            var doc = docs.GetMethod($"M:{docId}.{docName}", sig.ParameterTypes);
            if (isCtor && doc?.Summary is not null && doc.Summary == docs.Get($"T:{docId}")?.Summary) doc = null; // constructeur de record
            var route = !isCtor && routes is not null && routes.TryGetValue(name, out var r) ? r.Format(paramNames) : null;
            members.Add(new MemberInfo(isCtor ? Constructors : Methods, signature, doc, route));
        }
    }

    // ---------- NSwag ----------

    private static string NSwagKind(MetadataReader md, TypeDefinition td, string name, string generator)
    {
        if ((td.Attributes & TypeAttributes.Interface) != 0) return "interface de client d'API, NSwag";
        if (name.StartsWith("ApiException")) return "exception d'API, NSwag";
        if (generator.StartsWith("NJsonSchema")) return KindOf(md, td) == "énumération" ? "énumération, NSwag" : "DTO, NSwag";
        return name.EndsWith("Client") ? "client d'API, NSwag" : KindOf(md, td) + ", NSwag";
    }

    // Retire le code technique de NSwag et les surcharges sans CancellationToken quand une version avec existe.
    private static void CleanNSwagMembers(List<MemberInfo> members)
    {
        // Constructeur sans paramètre des DTO : évident, inutile dans le catalogue.
        members.RemoveAll(m => m.Category == Constructors && m.Signature.EndsWith("()"));
        members.RemoveAll(m => NSwagSupport.NoiseMembers.Any(n => m.Signature.Contains($" {n}(") || m.Signature.Contains($" {n} {{") || m.Signature.Contains($" {n}<")));

        static string NameOf(MemberInfo m) => CatalogWriter.MethodName(m.Signature).Split('<')[0];
        var withToken = members.Where(m => m.Category == Methods && m.Signature.Contains("CancellationToken"))
            .Select(NameOf).ToHashSet();
        members.RemoveAll(m => m.Category == Methods && withToken.Contains(NameOf(m)) && !m.Signature.Contains("CancellationToken"));
    }

    // ---------- Types ----------

    private static bool IsVisible(MetadataReader md, TypeDefinition td)
    {
        var visibility = td.Attributes & TypeAttributes.VisibilityMask;
        if (visibility == TypeAttributes.Public) return true;
        if (visibility is TypeAttributes.NestedPublic or TypeAttributes.NestedFamily or TypeAttributes.NestedFamORAssem)
            return IsVisible(md, md.GetTypeDefinition(td.GetDeclaringType()));
        return false;
    }

    private static string KindOf(MetadataReader md, TypeDefinition td)
    {
        var attrs = td.Attributes;
        if ((attrs & TypeAttributes.Interface) != 0) return "interface";

        var baseType = BaseTypeFullName(md, td);
        var isRecord = td.GetMethods().Any(h => md.GetString(md.GetMethodDefinition(h).Name) == "PrintMembers");
        if (baseType == "System.Enum") return "énumération";
        if (baseType == "System.ValueType") return isRecord ? "record struct" : "struct";
        if (baseType == "System.MulticastDelegate") return "délégué";
        if (isRecord) return "record";
        if ((attrs & TypeAttributes.Abstract) != 0 && (attrs & TypeAttributes.Sealed) != 0) return "classe statique";
        if ((attrs & TypeAttributes.Abstract) != 0) return "classe abstraite";
        return "classe";
    }

    private static string? BaseTypeFullName(MetadataReader md, TypeDefinition td)
    {
        var bt = td.BaseType;
        if (bt.IsNil) return null;
        return bt.Kind switch
        {
            HandleKind.TypeReference => md.GetTypeReference((TypeReferenceHandle)bt) is var r ? $"{md.GetString(r.Namespace)}.{md.GetString(r.Name)}" : null,
            HandleKind.TypeDefinition => md.GetTypeDefinition((TypeDefinitionHandle)bt) is var d ? $"{md.GetString(d.Namespace)}.{md.GetString(d.Name)}" : null,
            _ => null
        };
    }

    private static string NamespaceOf(MetadataReader md, TypeDefinition td)
    {
        while (!td.GetDeclaringType().IsNil) td = md.GetTypeDefinition(td.GetDeclaringType());
        return md.GetString(td.Namespace);
    }

    // Nom affiché sans arité : Outer.Inner
    private static string DisplayName(MetadataReader md, TypeDefinitionHandle h)
    {
        var td = md.GetTypeDefinition(h);
        var name = md.GetString(td.Name).Split('`')[0];
        return td.GetDeclaringType().IsNil ? name : $"{DisplayName(md, td.GetDeclaringType())}.{name}";
    }

    // Nom utilisé par les commentaires XML : Namespace.Outer.Inner`1
    private static string DocName(MetadataReader md, TypeDefinitionHandle h)
    {
        var td = md.GetTypeDefinition(h);
        var name = md.GetString(td.Name);
        if (!td.GetDeclaringType().IsNil) return $"{DocName(md, td.GetDeclaringType())}.{name}";
        var ns = md.GetString(td.Namespace);
        return ns.Length == 0 ? name : $"{ns}.{name}";
    }

    // ---------- Utilitaires ----------

    private static string? Access(MethodAttributes a, bool typeIsSealed) => (a & MethodAttributes.MemberAccessMask) switch
    {
        MethodAttributes.Public => "public",
        MethodAttributes.Family when !typeIsSealed => "protected",
        MethodAttributes.FamORAssem when !typeIsSealed => "protected",
        _ => null
    };

    private static string? Access(FieldAttributes a, bool typeIsSealed) => (a & FieldAttributes.FieldAccessMask) switch
    {
        FieldAttributes.Public => "public",
        FieldAttributes.Family when !typeIsSealed => "protected",
        FieldAttributes.FamORAssem when !typeIsSealed => "protected",
        _ => null
    };

    private static bool HasAttribute(MetadataReader md, CustomAttributeHandleCollection attributes, string attributeName)
    {
        foreach (var h in attributes)
        {
            var ca = md.GetCustomAttribute(h);
            EntityHandle parent = ca.Constructor.Kind switch
            {
                HandleKind.MemberReference => md.GetMemberReference((MemberReferenceHandle)ca.Constructor).Parent,
                HandleKind.MethodDefinition => md.GetMethodDefinition((MethodDefinitionHandle)ca.Constructor).GetDeclaringType(),
                _ => default
            };
            var name = parent.Kind switch
            {
                HandleKind.TypeReference => md.GetString(md.GetTypeReference((TypeReferenceHandle)parent).Name),
                HandleKind.TypeDefinition => md.GetString(md.GetTypeDefinition((TypeDefinitionHandle)parent).Name),
                _ => null
            };
            if (name == attributeName) return true;
        }
        return false;
    }

    // Valeurs des énumérations de l'assembly, pour afficher "ErrorType.Failure" au lieu de "0".
    private static Dictionary<string, Dictionary<long, string>> ReadEnumValues(MetadataReader md)
    {
        var result = new Dictionary<string, Dictionary<long, string>>();
        foreach (var h in md.TypeDefinitions)
        {
            var td = md.GetTypeDefinition(h);
            if (BaseTypeFullName(md, td) != "System.Enum") continue;
            var values = new Dictionary<long, string>();
            foreach (var fh in td.GetFields())
            {
                var f = md.GetFieldDefinition(fh);
                if ((f.Attributes & FieldAttributes.Literal) == 0) continue;
                if (ReadConstant(md, f.GetDefaultValue()) is IConvertible c && c is not string)
                    values.TryAdd(Convert.ToInt64(c), md.GetString(f.Name));
            }
            result[DisplayName(md, h)] = values;
        }
        return result;
    }

    private static readonly HashSet<string> ValueTypes =
        ["bool", "byte", "sbyte", "char", "short", "ushort", "int", "uint", "long", "ulong", "float", "double", "decimal",
         "CancellationToken", "TimeSpan", "DateTime", "DateTimeOffset", "DateOnly", "TimeOnly", "Guid"];

    private static string FormatDefault(MetadataReader md, ConstantHandle handle, string parameterType, Dictionary<string, Dictionary<long, string>> enums)
    {
        if (handle.IsNil) return "default";
        var value = ReadConstant(md, handle);
        if (value is null) return ValueTypes.Contains(parameterType) ? "default" : "null";
        if (enums.TryGetValue(parameterType, out var names) && value is IConvertible c && c is not string &&
            names.TryGetValue(Convert.ToInt64(c), out var enumName))
            return $"{parameterType}.{enumName}";
        return FormatConstant(md, handle);
    }

    private static string FormatConstant(MetadataReader md, ConstantHandle handle) => ReadConstant(md, handle) switch
    {
        null => "null",
        string s => $"\"{s}\"",
        bool b => b ? "true" : "false",
        char ch => $"'{ch}'",
        IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        var other => other.ToString() ?? "?"
    };

    private static object? ReadConstant(MetadataReader md, ConstantHandle handle)
    {
        if (handle.IsNil) return null;
        var constant = md.GetConstant(handle);
        var reader = md.GetBlobReader(constant.Value);
        return constant.TypeCode switch
        {
            ConstantTypeCode.Boolean => reader.ReadBoolean(),
            ConstantTypeCode.Char => reader.ReadChar(),
            ConstantTypeCode.SByte => reader.ReadSByte(),
            ConstantTypeCode.Byte => reader.ReadByte(),
            ConstantTypeCode.Int16 => reader.ReadInt16(),
            ConstantTypeCode.UInt16 => reader.ReadUInt16(),
            ConstantTypeCode.Int32 => reader.ReadInt32(),
            ConstantTypeCode.UInt32 => reader.ReadUInt32(),
            ConstantTypeCode.Int64 => reader.ReadInt64(),
            ConstantTypeCode.UInt64 => reader.ReadUInt64(),
            ConstantTypeCode.Single => reader.ReadSingle(),
            ConstantTypeCode.Double => reader.ReadDouble(),
            ConstantTypeCode.String => reader.ReadUTF16(reader.Length),
            _ => null
        };
    }
}
