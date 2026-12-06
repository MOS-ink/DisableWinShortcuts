# Stage a four-file overlay for the existing mosink.top/workshop (no SSH or live writes).
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$Workshop,
    [Parameter(Mandatory)] [string]$Output,
    [string]$Release = "$PSScriptRoot\..\releases\latest"
)
$ErrorActionPreference = 'Stop'
$Workshop = (Resolve-Path -LiteralPath $Workshop).Path
$Release = (Resolve-Path -LiteralPath $Release).Path
if (Test-Path -LiteralPath $Output) { throw 'Choose a new, unused output directory.' }

# Start from the current catalogue, never a single-product replacement.
$catalogue = [IO.File]::ReadAllText((Join-Path $Workshop 'tools.json'))
if (-not $catalogue.TrimStart().StartsWith('[')) { throw 'Expected a JSON array.' }
[object[]]$tools = ConvertFrom-Json -InputObject $catalogue
$entries = @($tools | Where-Object { $_.name -ceq 'DisableWinShortcuts' })
if ($entries.Count -ne 1) { throw 'Expected exactly one DisableWinShortcuts entry.' }
$tool = $entries[0]
$index = [IO.File]::ReadAllText((Join-Path $Workshop 'index.html'))
$names = 'DisableWinShortcutsSetup.exe', 'DisableWinShortcuts.exe'
$version = (Get-Item -LiteralPath (Join-Path $Release $names[0])).VersionInfo.FileVersion
if ($version -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') { throw 'Missing file version: build the release first.' }
$tool.version = "v$version"
$note = '无托盘模式不再占用 Alt+Tab 窗口列表。'
if (-not $tool.desc.Contains($note)) { $tool.desc += $note }

foreach ($name in $names) {
    $file = Get-Item -LiteralPath (Join-Path $Release $name)
    if ($file.VersionInfo.FileVersion -ne $version) { throw 'Mismatched installer and portable versions.' }
    $path = '/workshop/files/' + $name
    $downloads = @($tool.downloads | Where-Object { ($_.url -split '\?', 2)[0] -ceq $path })
    if ($downloads.Count -ne 1) { throw "Expected one download for $name." }
    $d = $downloads[0]
    $d.sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $file.FullName).Hash.ToLowerInvariant()
    $d.size = ('{0:0.##} KB' -f ($file.Length / 1KB))
    $d.url = $path + '?v=' + $d.sha256.Substring(0, 12)

    # Update only the corresponding plain-HTML fallback link; keep the rest of the page intact.
    $link = [regex]('(?<before><a\b[^>]*\bhref=")' + [regex]::Escape($path) + '(?:\?[^"#]*)?(?<after>"[^>]*>[^<>（]*)（[^<>）]+）(?=</a>)')
    if ($link.Matches($index).Count -ne 1) { throw "Expected one HTML fallback link for $name." }
    $index = $link.Replace($index, { param($m) $m.Groups['before'].Value + $d.url + $m.Groups['after'].Value + '（' + $d.size + '）' })
}

$dir = (New-Item -ItemType Directory -Path $Output).FullName
$files = (New-Item -ItemType Directory -Path (Join-Path $dir 'files')).FullName
foreach ($name in $names) { Copy-Item -LiteralPath (Join-Path $Release $name) -Destination (Join-Path $files $name) }
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $dir 'index.html'), $index, $utf8)
[IO.File]::WriteAllText((Join-Path $dir 'tools.json'), (ConvertTo-Json -InputObject $tools -Depth 32) + "`n", $utf8)
Write-Output "Staged DisableWinShortcuts v$version for /workshop/: $dir"
