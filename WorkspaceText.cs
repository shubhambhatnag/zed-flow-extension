using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace ZedWorkspaces;

internal static class WorkspaceText
{
    private static readonly Lazy<bool> HasSystemIcu = new(() =>
    {
        if (!NativeLibrary.TryLoad("icu.dll", typeof(WorkspaceText).Assembly, DllImportSearchPath.System32, out var library))
            return false;
        try
        {
            return NativeLibrary.TryGetExport(library, "u_strToLower", out _) &&
                NativeLibrary.TryGetExport(library, "u_strToTitle", out _);
        }
        finally { NativeLibrary.Free(library); }
    });

    // Python used full Unicode casing for both display and persistent history keys.
    // The managed invariant mapping is sufficient except for expansions and contextual sigma.
    public static string Lower(string text)
    {
        if (text.AsSpan().IndexOfAny('İ', 'Σ') < 0 || !HasSystemIcu.Value)
            return text.ToLowerInvariant();

        var output = new char[text.Length * 2 + 1];
        int error = 0;
        int length = ToLower(output, output.Length, text, text.Length, "", ref error);
        return error <= 0 ? new string(output, 0, length) : text.ToLowerInvariant();
    }

    public static string Capitalize(string text)
    {
        if (text.Length == 0) return text;
        int width = Rune.TryGetRuneAt(text, 0, out var first) ? first.Utf16SequenceLength : 1;
        var initial = text[..width];
        var title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(initial);
        if (text[0] > 127 && HasSystemIcu.Value)
        {
            var output = new char[8]; // A full title mapping expands one scalar to at most three.
            int error = 0;
            int length = ToTitle(output, output.Length, initial, width, IntPtr.Zero, "", ref error);
            if (error <= 0) title = new string(output, 0, length);
        }
        // Lower the whole name so a final sigma sees its preceding character.
        return title + Lower(text)[Lower(initial).Length..];
    }

    [DllImport("icu.dll", EntryPoint = "u_strToLower", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int ToLower([Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.U2)] char[] dest,
        int capacity, [MarshalAs(UnmanagedType.LPWStr)] string source, int length,
        [MarshalAs(UnmanagedType.LPStr)] string locale, ref int error);

    [DllImport("icu.dll", EntryPoint = "u_strToTitle", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int ToTitle([Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.U2)] char[] dest,
        int capacity, [MarshalAs(UnmanagedType.LPWStr)] string source, int length, IntPtr iterator,
        [MarshalAs(UnmanagedType.LPStr)] string locale, ref int error);
}
