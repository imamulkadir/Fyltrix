#Requires -Version 5.1
<#
Runs "dotnet test" on an invisible Windows desktop of its own. Test windows there can't take the keyboard from whoever uses
this computer, and keys or clicks meant for other programs can't end up in a test. Every call gets another desktop, so several
can run at the same time. The checks themselves are the same; the exit code is that of dotnet test.
A few tests need the real desktop (mouse capture, which window is in front, Windows' accessibility scrolling). They are marked:
run them the ordinary way with --filter Desktop=Real, and everything else here with --filter Desktop!=Real.
Example: .\tools\Test-OnOwnDesktop.ps1 .\tests\Fyltrix.Tests\Fyltrix.Tests.csproj -p:Platform=x64 --filter Desktop!=Real
#>
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
public static class OwnDesktop
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo { public int cb; public string reserved, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, reserved2; public IntPtr reserved3, input, output, error; }
    [StructLayout(LayoutKind.Sequential)] struct ProcessInfo { public IntPtr process, thread; public int pid, tid; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessW(string app, StringBuilder line, IntPtr pa, IntPtr ta, bool inherit, int flags, IntPtr env, string dir, ref StartupInfo si, out ProcessInfo pi);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int which);
    public static int Run(string line, string dir)
    {
        string name = "FyltrixTests-" + Guid.NewGuid().ToString("N");
        IntPtr desktop = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); // GENERIC_ALL, for this desktop only
        if (desktop == IntPtr.Zero) throw new Win32Exception();
        try
        {
            var si = new StartupInfo { desktop = "winsta0\\" + name, flags = 0x100, input = GetStdHandle(-10), output = GetStdHandle(-11), error = GetStdHandle(-12) };
            si.cb = Marshal.SizeOf(si);
            ProcessInfo pi;
            if (!CreateProcessW(null, new StringBuilder(line), IntPtr.Zero, IntPtr.Zero, true, 0, IntPtr.Zero, dir, ref si, out pi)) throw new Win32Exception();
            CloseHandle(pi.thread);
            while (WaitForSingleObject(pi.process, 200) == 0x102) { }
            int code; GetExitCodeProcess(pi.process, out code); CloseHandle(pi.process);
            return code;
        }
        finally { CloseDesktop(desktop); }
    }
}
'@
# $args, not a parameter: PowerShell would take -p for one of its own. It cuts -p:Platform=x64 in two.
$whole = New-Object Collections.Generic.List[string]
foreach ($a in $args) { if ($whole.Count -and $whole[$whole.Count - 1] -match '^-p:?$') { $whole[$whole.Count - 1] = '-p:' + $a } else { $whole.Add([string]$a) } }
$quoted = $whole | ForEach-Object { if ($_ -match '[\s"&|]') { '"' + $_.Replace('"', '\"') + '"' } else { $_ } }
exit [OwnDesktop]::Run(('"{0}" test {1}' -f (Get-Command dotnet).Source, ($quoted -join ' ')), (Get-Location).Path)
