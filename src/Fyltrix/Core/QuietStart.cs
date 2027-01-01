using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Fyltrix.Core;

/// <summary>Starts a program without the busy pointer that Windows otherwise shows for some seconds. For Fyltrix' own windows, where the
/// user sees what happens.</summary>
internal static class QuietStart
{
    internal static Process Run(string program, string folder, params string[] arguments)
    {
        var line = new StringBuilder(Quoted(program));
        foreach (var a in arguments) line.Append(' ').Append(Quoted(a));
        var info = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>(), Flags = 0x80 /* STARTF_FORCEOFFFEEDBACK */ };
        if (!CreateProcessW(program, line, 0, 0, false, 0, 0, folder, ref info, out var made)) throw new Win32Exception();
        try { return Process.GetProcessById(made.Id); } // its handle is still open here, so the number can't belong to another one
        finally { CloseHandle(made.Thread); CloseHandle(made.Process); }
    }

    /// <summary>As programs take their command line apart: quotes, and backslashes before one, need a backslash.</summary>
    internal static string Quoted(string argument)
    {
        if (argument.Length > 0 && argument.IndexOfAny([' ', '\t', '"']) < 0) return argument;
        var text = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in argument)
        {
            if (c == '\\') { slashes++; continue; }
            text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
            slashes = 0;
        }
        return text.Append('\\', slashes * 2).Append('"').ToString();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo { public int Size; public nint Reserved, Desktop, Title; public int X, Y, Width, Height, Columns, Rows, Fill, Flags; public short Show, More; public nint More2, Input, Output, Error; }
    [StructLayout(LayoutKind.Sequential)] private struct Made { public nint Process, Thread; public int Id, ThreadId; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessW(string program, StringBuilder line, nint a, nint b, bool inherit, int flags, nint environment, string folder, ref StartupInfo info, out Made made);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
}
