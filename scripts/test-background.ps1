# Run on an interactive Windows desktop, with no other instance running.
[CmdletBinding()]
param([string]$Exe = "$PSScriptRoot\..\releases\latest\DisableWinShortcuts.exe")
$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path -LiteralPath $Exe).Path
if (Get-Process -Name DisableWinShortcuts -ErrorAction SilentlyContinue) {
    throw 'Exit the existing instance before running this test.'
}

if (-not ('BackgroundProbe' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
public static class BackgroundProbe {
    private delegate bool Visitor(IntPtr window, IntPtr unused);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Visitor visit, IntPtr unused);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("kernel32.dll", SetLastError=true)] public static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint pid);
    public static int VisibleWindows(uint target) {
        int count = 0;
        if (!EnumWindows(delegate(IntPtr window, IntPtr unused) {
            uint pid; GetWindowThreadProcessId(window, out pid);
            if (pid == target && IsWindowVisible(window)) count++;
            return true;
        }, IntPtr.Zero)) throw new InvalidOperationException("Cannot enumerate desktop windows.");
        return count;
    }
}
'@
}

function Assert-Reply($process, $command, $expected) {
    $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', 'DisableWinShortcuts_Control_v2', [IO.Pipes.PipeDirection]::InOut)
    try {
        $pipe.Connect(4000)
        [uint32]$owner = 0
        if (-not [BackgroundProbe]::GetNamedPipeServerProcessId($pipe.SafePipeHandle, [ref]$owner) -or $owner -ne $process.Id) {
            throw 'Refusing to send a command to a different instance.'
        }
        $writer = [IO.StreamWriter]::new($pipe); $writer.AutoFlush = $true
        $reader = [IO.StreamReader]::new($pipe)
        $writer.WriteLine($command)
        $line = $reader.ReadLineAsync()
        if (-not $line.Wait(4000) -or $line.Result -cne $expected) { throw "Unexpected or timed-out reply to $command (expected: $expected)." }
    } finally { $pipe.Dispose() }
}

foreach ($mode in 'no-tray', 'tray') {
    $p = Start-Process -FilePath $Exe -ArgumentList "--$mode" -PassThru
    try {
        if (-not $p.WaitForInputIdle(5000)) { throw "Message loop did not become idle in $mode mode." }
        $tray = [int]($mode -eq 'tray')
        Assert-Reply $p STATUS "RUNNING tray=$tray enabled=1"
        if (-not $tray) {
            # Wait through startup as well: an early pipe reply can precede a form being shown.
            for ($sample = 0; $sample -lt 6; $sample++) {
                if ($p.WaitForExit(100)) { throw 'No-tray mode exited during the window check.' }
                $count = [BackgroundProbe]::VisibleWindows($p.Id)
                if ($count -ne 0) { throw "No-tray mode has $count visible top-level window(s)." }
            }
            Write-Host 'PASS no-tray: zero visible top-level windows.'
        }
        Assert-Reply $p PAUSE 'OK PAUSED'
        Assert-Reply $p STATUS "RUNNING tray=$tray enabled=0"
        Assert-Reply $p RESUME 'OK RESUMED'
        Assert-Reply $p STATUS "RUNNING tray=$tray enabled=1"
        Assert-Reply $p QUIT 'OK QUITTING'
        if (-not $p.WaitForExit(5000)) { throw "Timed out waiting for $mode mode to exit." }
        if ($p.ExitCode -ne 0) { throw "$mode mode exited with code $($p.ExitCode)." }
        Write-Host "PASS ${mode}: STATUS, PAUSE, RESUME, QUIT and exit code 0."
    } finally {
        if (-not $p.HasExited) { $p.Kill(); $p.WaitForExit() } # Only the test child.
        $p.Dispose()
    }
}
