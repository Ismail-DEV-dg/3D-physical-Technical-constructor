using System.Runtime.InteropServices;

namespace ApiCatalogGenerator;

internal sealed class ClangTranslation : IDisposable
{
    private const uint DetailedPreprocessingRecord = 1;
    private IntPtr index;
    private IntPtr unit;

    internal ClangTranslation(TranslationInput input)
    {
        index = ClangApi.clang_createIndex(0, 0);
        var arguments = input.Arguments.Select(Marshal.StringToCoTaskMemUTF8).ToArray();
        try
        {
            var code = ClangApi.clang_parseTranslationUnit2(index, Path.GetFullPath(input.Source), arguments,
                arguments.Length, IntPtr.Zero, 0, DetailedPreprocessingRecord, out unit);
            if (code != 0 || unit == IntPtr.Zero)
                throw new InvalidDataException($"libclang could not parse {input.Board} ({code}).");
            Validate(input);
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            foreach (var argument in arguments)
                Marshal.FreeCoTaskMem(argument);
        }
    }

    internal ClangApi.Cursor Root => ClangApi.clang_getTranslationUnitCursor(unit);

    private void Validate(TranslationInput input)
    {
        var rejected = new List<string>();
        var diagnostics = ClangApi.clang_getNumDiagnostics(unit);
        for (uint i = 0; i < diagnostics; i++)
        {
            var diagnostic = ClangApi.clang_getDiagnostic(unit, i);
            try
            {
                var severity = ClangApi.clang_getDiagnosticSeverity(diagnostic);
                if (severity < 2)
                    continue;
                var message = ClangApi.Text(ClangApi.clang_formatDiagnostic(diagnostic,
                    ClangApi.clang_defaultDiagnosticDisplayOptions()));
                if (severity >= 3 || input.ExpectedWarnings?.Any(value =>
                    message.Contains(value, StringComparison.Ordinal)) != true)
                {
                    rejected.Add(message);
                }
            }
            finally
            {
                ClangApi.clang_disposeDiagnostic(diagnostic);
            }
        }
        if (rejected.Count != 0)
            throw new InvalidDataException(string.Join(Environment.NewLine, rejected));
    }

    public void Dispose()
    {
        if (unit != IntPtr.Zero)
        {
            ClangApi.clang_disposeTranslationUnit(unit);
            unit = IntPtr.Zero;
        }
        if (index != IntPtr.Zero)
        {
            ClangApi.clang_disposeIndex(index);
            index = IntPtr.Zero;
        }
    }
}
