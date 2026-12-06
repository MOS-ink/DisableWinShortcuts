# build.ps1 - Build DisableWinShortcuts main program and installer
# Usage: run .\scripts\build.ps1 from project root
# Output: releases\latest\

[CmdletBinding()]
param(
    [switch]$Clean
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$outDir = Join-Path $root "releases\latest"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    Write-Error "csc.exe not found. Please install .NET Framework 4.8."
    exit 1
}

Write-Host "=== DisableWinShortcuts Build ===" -ForegroundColor Cyan
Write-Host "Root: $root"
Write-Host "Output: $outDir"
Write-Host ""

# Clean
if ($Clean -and (Test-Path $outDir)) {
    Write-Host "[1/4] Cleaning old output..." -ForegroundColor Yellow
    Remove-Item $outDir -Recurse -Force
}

New-Item -ItemType Directory -Path $outDir -Force | Out-Null

# Build main program
Write-Host "[2/4] Building DisableWinShortcuts.exe..." -ForegroundColor Yellow
$mainSrc = Join-Path $root "src\DisableWinShortcuts.cs"
$versionSrc = Join-Path $root "src\ReleaseInfo.cs"
$mainOut = Join-Path $outDir "DisableWinShortcuts.exe"
& $csc /nologo /codepage:65001 /target:winexe /platform:anycpu /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$mainOut" $versionSrc $mainSrc
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $mainOut)) {
    Write-Error "Main program build failed"
    exit 1
}
$mainKB = [math]::Round((Get-Item $mainOut).Length / 1KB)
Write-Host "  OK: $mainOut ($mainKB KB)" -ForegroundColor Green

# Build installer (with embedded main program)
Write-Host "[3/4] Building DisableWinShortcutsSetup.exe..." -ForegroundColor Yellow
$instSrc = Join-Path $root "src\Installer.cs"
$instOut = Join-Path $outDir "DisableWinShortcutsSetup.exe"
& $csc /nologo /codepage:65001 /target:winexe /platform:anycpu /r:System.Windows.Forms.dll /r:System.Drawing.dll "/resource:$mainOut,DisableWinShortcuts.exe" "/out:$instOut" $versionSrc $instSrc
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $instOut)) {
    Write-Error "Installer build failed"
    exit 1
}
$instKB = [math]::Round((Get-Item $instOut).Length / 1KB)
Write-Host "  OK: $instOut ($instKB KB)" -ForegroundColor Green

# Verify embedded resource
Write-Host "[4/4] Verifying embedded resource..." -ForegroundColor Yellow
$asm = [System.Reflection.Assembly]::Load([IO.File]::ReadAllBytes($instOut))
$payload = $asm.GetManifestResourceStream('DisableWinShortcuts.exe')
if (-not $payload) { throw 'Installer is missing the embedded main program.' }
try {
    if ((Get-FileHash -Algorithm SHA256 -InputStream $payload).Hash -ne (Get-FileHash -Algorithm SHA256 -LiteralPath $mainOut).Hash) {
        throw 'Embedded main program differs from the portable build.'
    }
} finally { $payload.Dispose() }
Write-Host '  OK: Embedded and portable executables are identical' -ForegroundColor Green

Write-Host ""
Write-Host "=== Build complete ===" -ForegroundColor Cyan
Write-Host "Output: $outDir"
Write-Host "  - DisableWinShortcuts.exe       (main program)"
Write-Host "  - DisableWinShortcutsSetup.exe  (installer)"
Write-Host ""
Write-Host "To publish, upload exe files to GitHub Release." -ForegroundColor DarkGray
