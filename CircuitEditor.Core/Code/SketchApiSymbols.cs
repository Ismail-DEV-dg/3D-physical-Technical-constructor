namespace CircuitEditor.Core.Code;

internal static class SketchApiSymbols
{
    internal static IEnumerable<ApiEntry> Read(IReadOnlyList<CppToken> tokens, int offset, BoardKind board,
        IReadOnlySet<string> knownTypes)
    {
        var scopes = new List<ApiEntry>();
        var scopeStarts = new Stack<int>();
        var pendingParameters = new List<ApiEntry>();
        var parameterDepth = 0;
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Offset >= offset && scopeStarts.Count > 0)
                break;
            if (token.Text == "{")
            {
                scopeStarts.Push(scopes.Count);
                scopes.AddRange(pendingParameters);
                pendingParameters.Clear();
                parameterDepth = 0;
                continue;
            }
            if (token.Text == "}" && scopeStarts.TryPop(out var start))
            {
                scopes.RemoveRange(start, scopes.Count - start);
                continue;
            }
            if (token.Text == ";" && pendingParameters.Count != 0)
            {
                pendingParameters.Clear();
                parameterDepth = 0;
            }
            if (token.Text == "#" && index + 2 < tokens.Count && tokens[index + 1].Text == "define"
                && tokens[index + 2].Line == token.Line)
            {
                var macro = tokens[index + 2];
                var text = string.Join(" ", tokens.Skip(index + 1).TakeWhile(item => item.Line == token.Line)
                    .Select(item => item.Text));
                scopes.Add(new("sketch:macro:" + macro.Offset, macro.Text, ApiEntryKind.Macro, [board],
                    Declaration: "#" + text, Description: "Макрос текущего скетча."));
                continue;
            }
            if (!knownTypes.Contains(token.Text) || index + 1 >= tokens.Count)
                continue;
            var nameIndex = index + 1;
            while (nameIndex < tokens.Count && tokens[nameIndex].Text is "*" or "&" or "const")
                nameIndex++;
            if (nameIndex + 1 >= tokens.Count)
                continue;
            var name = tokens[nameIndex];
            if (name.Text.Length == 0 || !char.IsAsciiLetter(name.Text[0]) && name.Text[0] != '_')
                continue;
            var after = tokens[nameIndex + 1].Text;
            if (after is not ("(" or ")" or "[" or "{" or "," or ";" or "="))
                continue;
            var isFunction = after == "(" && scopeStarts.Count == 0 &&
                LooksLikeFunction(tokens, nameIndex + 2, knownTypes);
            var type = token.Text;
            var declaration = string.Join(" ", tokens.Skip(index).Take(nameIndex - index + 1).Select(item => item.Text));
            ApiEntry entry;
            if (isFunction)
            {
                var parameters = ReadParameters(tokens, nameIndex + 2, knownTypes).ToArray();
                var signature = $"{declaration}({string.Join(", ", parameters.Select(p => p.Type + " " + p.Name))})";
                entry = new("sketch:function:" + name.Offset, name.Text, ApiEntryKind.Function, [board],
                    Declaration: signature, Overloads: [new(signature, type, parameters)], Description: "Функция текущего скетча.");
                parameterDepth++;
            }
            else
            {
                entry = new("sketch:variable:" + name.Offset, name.Text, ApiEntryKind.Variable, [board],
                    Declaration: declaration, ValueType: type, Description: "Переменная текущего скетча.");
            }
            if (parameterDepth > 0 && !isFunction)
                pendingParameters.Add(entry);
            else
                scopes.Add(entry);
        }
        return scopes.AsEnumerable().Reverse().DistinctBy(entry => entry.Name, StringComparer.Ordinal);
    }

    private static bool LooksLikeFunction(IReadOnlyList<CppToken> tokens, int index, IReadOnlySet<string> types) =>
        index < tokens.Count && (tokens[index].Text is ")" or "const" || types.Contains(tokens[index].Text));

    private static IEnumerable<ApiParameter> ReadParameters(IReadOnlyList<CppToken> tokens, int index,
        IReadOnlySet<string> types)
    {
        for (; index + 1 < tokens.Count && tokens[index].Text != ")"; index++)
        {
            if (!types.Contains(tokens[index].Text))
                continue;
            var name = index + 1;
            while (name < tokens.Count && tokens[name].Text is "*" or "&" or "const")
                name++;
            if (name >= tokens.Count || tokens[name].Text is ")" or ",")
                continue;
            yield return new(string.Join(" ", tokens.Skip(index).Take(name - index).Select(item => item.Text)),
                tokens[name].Text);
            index = name;
        }
    }
}
