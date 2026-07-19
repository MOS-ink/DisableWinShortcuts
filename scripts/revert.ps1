# revert.ps1 — 一键恢复所有 Win 组合键快捷键
# 用法：右键此文件 → "使用 PowerShell 运行"，或在 PowerShell 中执行：
#   powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\DisableWinShortcuts\revert.ps1"

Write-Host "正在恢复 Win 组合键快捷键..." -ForegroundColor Cyan

# 1. 终止正在运行的屏蔽程序
$p = Get-Process -Name "DisableWinShortcuts" -ErrorAction SilentlyContinue
if ($p) {
    $p | Stop-Process -Force
    Write-Host "  已终止进程 (PID $($p.Id -join ','))" -ForegroundColor Green
} else {
    Write-Host "  程序未在运行" -ForegroundColor Gray
}

# 2. 删除开机自启快捷方式
$lnk = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup\DisableWinShortcuts.lnk"
if (Test-Path $lnk) {
    Remove-Item $lnk -Force
    Write-Host "  已删除自启快捷方式" -ForegroundColor Green
} else {
    Write-Host "  自启快捷方式不存在" -ForegroundColor Gray
}

# 3. 询问是否删除程序文件
$exe = "$env:LOCALAPPDATA\DisableWinShortcuts\DisableWinShortcuts.exe"
if (Test-Path $exe) {
    $ans = Read-Host "是否删除程序文件 DisableWinShortcuts.exe？(Y/N)"
    if ($ans -match "^[Yy]") {
        Remove-Item "$env:LOCALAPPDATA\DisableWinShortcuts" -Recurse -Force
        Write-Host "  已删除程序文件夹" -ForegroundColor Green
    } else {
        Write-Host "  保留程序文件（可手动删除 $env:LOCALAPPDATA\DisableWinShortcuts）" -ForegroundColor Gray
    }
}

Write-Host ""
Write-Host "完成！所有 Win 组合键快捷键已立即恢复。" -ForegroundColor Cyan
Write-Host "(如需重新启用，运行 $env:LOCALAPPDATA\DisableWinShortcuts\DisableWinShortcuts.exe 即可)" -ForegroundColor DarkGray
Start-Sleep -Seconds 3
