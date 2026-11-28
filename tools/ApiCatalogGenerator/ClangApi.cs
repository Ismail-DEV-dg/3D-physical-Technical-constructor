using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace ApiCatalogGenerator;

internal static partial class ClangApi
{
    private const string Library = "libclang";
    private const uint LoadLibrarySearchDllLoadDir = 0x00000100;
    private const uint LoadLibrarySearchDefaultDirs = 0x00001000;

    internal static void Initialize(string path) =>
        NativeLibrary.SetDllImportResolver(typeof(ClangApi).Assembly, (name, _, _) =>
        {
            if (name != Library)
                return IntPtr.Zero;

            var handle = LoadLibraryEx(Path.GetFullPath(path), IntPtr.Zero,
                LoadLibrarySearchDllLoadDir | LoadLibrarySearchDefaultDirs);
            return handle != IntPtr.Zero
                ? handle
                : throw new DllNotFoundException($"Cannot load libclang (Win32 error {Marshal.GetLastPInvokeError()}).");
        });

    [DllImport("kernel32", EntryPoint = "LoadLibraryExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryEx(string fileName, IntPtr file, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Cursor(uint Kind, int Index, IntPtr Data0, IntPtr Data1, IntPtr Data2);

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct CXString(IntPtr Data, uint Flags);

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct CXType(uint Kind, IntPtr Data0, IntPtr Data1);

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Location(IntPtr Data0, IntPtr Data1, uint Offset);

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Range(IntPtr Data0, IntPtr Data1, uint Start, uint End);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate uint Visitor(Cursor cursor, Cursor parent, IntPtr context);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr clang_createIndex(int excludePchDeclarations, int displayDiagnostics);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int clang_parseTranslationUnit2(IntPtr index,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string source, [In] IntPtr[] arguments,
        int argumentCount, IntPtr unsavedFiles, uint unsavedCount, uint options, out IntPtr unit);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void clang_disposeIndex(IntPtr index);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void clang_disposeTranslationUnit(IntPtr unit);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern Cursor clang_getTranslationUnitCursor(IntPtr unit);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern uint clang_visitChildren(Cursor parent, Visitor visitor, IntPtr context);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXString clang_getCursorSpelling(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXString clang_getCursorKindSpelling(uint kind);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXString clang_getClangVersion();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern Cursor clang_getCursorSemanticParent(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern uint clang_getCXXAccessSpecifier(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern uint clang_getCursorAvailability(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXType clang_getCursorType(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXType clang_getCursorResultType(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXType clang_getTypedefDeclUnderlyingType(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXString clang_getTypeSpelling(CXType type);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int clang_Cursor_getNumArguments(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern Cursor clang_Cursor_getArgument(Cursor cursor, uint index);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern Location clang_getCursorLocation(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern Range clang_getCursorExtent(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern Location clang_getRangeStart(Range range);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern Location clang_getRangeEnd(Range range);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void clang_getExpansionLocation(Location location, out IntPtr file, out uint line,
        out uint column, out uint offset);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXString clang_getFileName(IntPtr file);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern uint clang_Cursor_isMacroFunctionLike(Cursor cursor);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern uint clang_getNumDiagnostics(IntPtr unit);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr clang_getDiagnostic(IntPtr unit, uint index);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern uint clang_getDiagnosticSeverity(IntPtr diagnostic);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern uint clang_defaultDiagnosticDisplayOptions();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern CXString clang_formatDiagnostic(IntPtr diagnostic, uint options);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void clang_disposeDiagnostic(IntPtr diagnostic);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr clang_getCString(CXString text);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern void clang_disposeString(CXString text);

    internal static string Text(CXString text)
    {
        try
        {
            return Marshal.PtrToStringUTF8(clang_getCString(text)) ?? "";
        }
        finally
        {
            clang_disposeString(text);
        }
    }

    internal static string TypeText(CXType type) =>
        AnonymousTypeLocation().Replace(Text(clang_getTypeSpelling(type)), "(${kind})");

    [GeneratedRegex(@"\((?<kind>(?:unnamed|anonymous)(?: [a-z]+)?) at [^\r\n]+?:\d+:\d+\)")]
    private static partial Regex AnonymousTypeLocation();
}
