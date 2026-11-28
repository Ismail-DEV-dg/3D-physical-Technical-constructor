using System.Text;

namespace ApiCatalogGenerator;

internal sealed class HeaderIndex(IEnumerable<HeaderInput> inputs)
{
    private readonly HeaderInput[] roots = inputs
        .Select(input => input with { Directory = Path.GetFullPath(input.Directory) })
        .OrderByDescending(input => input.Directory.Length)
        .ToArray();
    private readonly Dictionary<IntPtr, (string Path, string Relative, HeaderInput Root)?> files = [];
    private readonly Dictionary<string, byte[]> sources = new(StringComparer.OrdinalIgnoreCase);

    internal (string Path, string Relative, HeaderInput Root)? Find(IntPtr file)
    {
        if (file == IntPtr.Zero)
            return null;
        if (files.TryGetValue(file, out var known))
            return known;

        var path = Path.GetFullPath(ClangApi.Text(ClangApi.clang_getFileName(file)));
        foreach (var root in roots)
        {
            var relative = Path.GetRelativePath(root.Directory, path).Replace('\\', '/');
            if (relative is "." or ".." || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative))
                continue;
            if (root.PublicHeaders is not null && !root.PublicHeaders.Contains(relative, StringComparer.Ordinal))
                continue;
            var header = (path, relative, root);
            files.Add(file, header);
            return header;
        }
        files.Add(file, null);
        return null;
    }

    internal string Text(ClangApi.Cursor cursor, string path)
    {
        var range = ClangApi.clang_getCursorExtent(cursor);
        ClangApi.clang_getExpansionLocation(ClangApi.clang_getRangeStart(range), out var from, out _, out _, out var start);
        ClangApi.clang_getExpansionLocation(ClangApi.clang_getRangeEnd(range), out var to, out _, out _, out var end);
        if (from == IntPtr.Zero || from != to || Find(from)?.Path != path || end < start)
            return "";
        if (!sources.TryGetValue(path, out var content))
        {
            content = File.ReadAllBytes(path);
            sources.Add(path, content);
        }
        return end <= content.Length ? Encoding.UTF8.GetString(content, (int)start, (int)(end - start)) : "";
    }
}
