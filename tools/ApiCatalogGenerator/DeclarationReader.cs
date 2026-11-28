using CircuitEditor.Core.Code;
using static ApiCatalogGenerator.ClangApi;

namespace ApiCatalogGenerator;

internal sealed class DeclarationReader(PackageInput package, TranslationInput input)
{
    private const uint Continue = 1;
    private const uint Recurse = 2;
    private const uint Deprecated = 1;
    private const uint NotAvailable = 2;
    private const uint NotAccessible = 3;
    private readonly HeaderIndex headers = new(package.Roots);
    private readonly List<ApiEntry> entries = [];
    private Exception? exception;

    internal IReadOnlyList<ApiEntry> Read()
    {
        using var translation = new ClangTranslation(input);
        clang_visitChildren(translation.Root, Visit, IntPtr.Zero);
        if (exception is not null)
            throw new InvalidDataException("Could not read a declaration.", exception);
        return entries;
    }

    private uint Visit(Cursor cursor, Cursor parent, IntPtr unused)
    {
        try
        {
            return ReadCursor(cursor, parent);
        }
        catch (Exception error)
        {
            exception = error;
            return 0;
        }
    }

    private uint ReadCursor(Cursor cursor, Cursor parent)
    {
        var kind = (CursorKind)cursor.Kind;
        if (kind == CursorKind.Namespace)
            return Text(clang_getCursorSpelling(cursor)).Length == 0 ? Continue : Recurse;
        if (kind == CursorKind.Linkage)
            return Recurse;
        if (clang_getCXXAccessSpecifier(cursor) is 2 or 3)
            return Continue;
        var availability = clang_getCursorAvailability(cursor);
        if (availability is NotAvailable or NotAccessible)
            return Continue;
        clang_getExpansionLocation(clang_getCursorLocation(cursor), out var file, out var line, out _, out _);
        if (headers.Find(file) is not { } header)
            return Continue;
        var name = Text(clang_getCursorSpelling(cursor));
        if (name.Length == 0 || IsAnonymous(name))
            return kind == CursorKind.Enum || IsClass(kind) ? Recurse : Continue;
        if (input.Board == BoardKind.Uno && header.Relative == "pins_arduino.h" && name is "A6" or "A7")
            return Continue;
        var classScope = IsClass((CursorKind)parent.Kind);
        var spelling = kind == CursorKind.Macro ? headers.Text(cursor, header.Path) : "";
        var type = TypeText(clang_getCursorType(cursor));
        var mapped = Map(kind, header.Relative, classScope, spelling, type);
        if (mapped is null)
            return Continue;
        var owner = Owner(cursor);
        var deprecated = availability == Deprecated;
        var urlPath = header.Root.SourcePrefix.TrimEnd('/') + "/" + header.Relative;
        var url = package.Source.Url.TrimEnd('/') + "/" + urlPath.TrimStart('/') + "#L" + line;
        var overload = mapped is ApiEntryKind.Function or ApiEntryKind.Method
            ? ReadOverload(cursor, kind, name, owner, type, header.Path, deprecated)
            : null;
        var declaration = mapped switch
        {
            ApiEntryKind.Macro when clang_Cursor_isMacroFunctionLike(cursor) != 0 => MacroSignature(cursor, name, header.Path),
            ApiEntryKind.Variable or ApiEntryKind.Constant => type.Length > 0 ? type + " " + name : name,
            _ => name
        };
        var include = header.Root.IncludeAs ?? (header.Root.PublicHeaders?.Count == 1
            ? header.Root.PublicHeaders[0]
            : header.Relative);
        entries.Add(new(
            $"{package.PackageId}:{urlPath}:{mapped}:{owner}:{name}", name, mapped.Value, [input.Board], owner,
            include, header.Root.Library, declaration, overload is null ? null : [overload],
            DocumentationUrl: url, RequiresInclude: header.Root.RequiresInclude, Deprecated: deprecated,
            ValueType: kind switch
            {
                CursorKind.Variable or CursorKind.Field => type,
                CursorKind.Typedef or CursorKind.TypeAlias => TypeText(clang_getTypedefDeclUnderlyingType(cursor)),
                _ => null
            },
            BaseTypes: IsClass(kind) ? ReadBaseTypes(cursor) : null));
        return IsClass(kind) || kind == CursorKind.Enum ? Recurse : Continue;
    }

    private static IReadOnlyList<string>? ReadBaseTypes(Cursor cursor)
    {
        var types = new List<string>();
        Visitor visit = (child, _, _) =>
        {
            if ((CursorKind)child.Kind == CursorKind.BaseSpecifier && clang_getCXXAccessSpecifier(child) == 1)
                types.Add(TypeText(clang_getCursorType(child)));
            return Continue;
        };
        clang_visitChildren(cursor, visit, IntPtr.Zero);
        return types.Count == 0 ? null : types;
    }

    private ApiOverload ReadOverload(Cursor cursor, CursorKind kind, string name, string? owner, string type,
        string path, bool deprecated)
    {
        var parameters = new List<ApiParameter>();
        var count = clang_Cursor_getNumArguments(cursor);
        for (uint i = 0; i < count; i++)
            parameters.Add(ReadParameter(clang_Cursor_getArgument(cursor, i), path));
        if (count < 0 && kind == CursorKind.FunctionTemplate)
        {
            Visitor visit = (parameter, _, _) =>
            {
                if ((CursorKind)parameter.Kind == CursorKind.Parameter)
                    parameters.Add(ReadParameter(parameter, path));
                return Continue;
            };
            clang_visitChildren(cursor, visit, IntPtr.Zero);
        }
        var result = kind is CursorKind.Constructor or CursorKind.Destructor
            ? "" : TypeText(clang_getCursorResultType(cursor));
        var signature = type.Length > 0 && count < 0 && parameters.Count == 0
            ? (owner is null ? name : owner + "::" + name) + " · " + type
            : MakeSignature(name, owner, result, type, parameters);
        return new(signature, result, parameters, deprecated);
    }

    private static string MakeSignature(string name, string? owner, string result, string type, List<ApiParameter> parameters)
    {
        var parts = parameters.Select(parameter => parameter.Type +
            (parameter.Name.Length == 0 ? "" : " " + parameter.Name) +
            (parameter.DefaultValue is null ? "" : " = " + parameter.DefaultValue)).ToList();
        if (type.Contains("...)", StringComparison.Ordinal) &&
            parameters.All(parameter => !parameter.Type.Contains("...", StringComparison.Ordinal)))
            parts.Add("...");
        var qualifiers = type.LastIndexOf(')') is var close && close >= 0 ? type[(close + 1)..] : "";
        return (result.Length == 0 ? "" : result + " ") + (owner is null ? "" : owner + "::") +
            name + "(" + string.Join(", ", parts) + ")" + qualifiers;
    }

    private ApiParameter ReadParameter(Cursor parameter, string path)
    {
        var type = TypeText(clang_getCursorType(parameter));
        var text = headers.Text(parameter, path);
        var tokens = CppTokenScanner.Scan(text, includeLiterals: true);
        var equal = tokens.FirstOrDefault(token => token.Text == "=");
        var defaultValue = equal is null ? null :
            string.Join(" ", tokens.SkipWhile(token => token.Offset <= equal.Offset).Select(token => token.Text));
        return new(type, Text(clang_getCursorSpelling(parameter)), defaultValue);
    }

    private string MacroSignature(Cursor cursor, string name, string path)
    {
        var declaration = headers.Text(cursor, path);
        var open = declaration.IndexOf('(');
        var close = declaration.IndexOf(')');
        if (open < 0 || close < open)
            return name;
        var parameters = CppTokenScanner.Scan(declaration[(open + 1)..close])
            .Select(token => token.Text);
        return name + "(" + string.Concat(parameters).Replace(",", ", ", StringComparison.Ordinal) + ")";
    }

    private static string? Owner(Cursor cursor)
    {
        var owners = new Stack<string>();
        var parent = clang_getCursorSemanticParent(cursor);
        while (parent.Kind != 0 && parent != cursor)
        {
            var kind = (CursorKind)parent.Kind;
            if (!IsClass(kind) && kind != CursorKind.Namespace)
                break;
            var name = Text(clang_getCursorSpelling(parent));
            if (name.Length != 0 && !IsAnonymous(name))
                owners.Push(name);
            cursor = parent;
            parent = clang_getCursorSemanticParent(cursor);
        }
        return owners.Count == 0 ? null : string.Join("::", owners);
    }

    private static bool IsClass(CursorKind kind) => kind is CursorKind.Class or CursorKind.Struct or CursorKind.Union
        or CursorKind.ClassTemplate or CursorKind.ClassTemplateSpecialization;

    private static bool IsAnonymous(string spelling) => spelling.StartsWith("(unnamed ", StringComparison.Ordinal)
        || spelling.StartsWith("(anonymous ", StringComparison.Ordinal);

    private static ApiEntryKind? Map(CursorKind kind, string header, bool classScope, string spelling, string type) => kind switch
    {
        CursorKind.Function or CursorKind.FunctionTemplate => classScope ? ApiEntryKind.Method : ApiEntryKind.Function,
        CursorKind.Method or CursorKind.Constructor or CursorKind.Destructor or CursorKind.Conversion => ApiEntryKind.Method,
        CursorKind.Typedef or CursorKind.TypeAlias or CursorKind.TypeAliasTemplate or CursorKind.Enum => ApiEntryKind.Type,
        CursorKind.EnumConstant => ApiEntryKind.Constant,
        CursorKind.Variable when type.StartsWith("const ", StringComparison.Ordinal) => ApiEntryKind.Constant,
        CursorKind.Variable or CursorKind.Field => ApiEntryKind.Variable,
        CursorKind.Macro when header.EndsWith("iom328p.h", StringComparison.Ordinal)
            && (spelling.Contains("_SFR_IO", StringComparison.Ordinal) || spelling.Contains("_SFR_MEM", StringComparison.Ordinal))
            => ApiEntryKind.Register,
        CursorKind.Macro => ApiEntryKind.Macro,
        _ when IsClass(kind) => ApiEntryKind.Class,
        _ => null
    };
}
