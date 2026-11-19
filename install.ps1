# Antigravity Usage & Model Monitor - PowerShell Installer
$ErrorActionPreference = "Stop"

Write-Host "=======================================================" -ForegroundColor Cyan
Write-Host "  Antigravity Usage & Model Monitor - Installer (PowerShell)" -ForegroundColor Cyan
Write-Host "=======================================================" -ForegroundColor Cyan
Write-Host ""

$SourceDir = $PSScriptRoot
$TargetParent = Join-Path $env:USERPROFILE ".gemini\config\plugins"
$TargetDir = Join-Path $TargetParent "antigravity-usage-monitor"

Write-Host "[*] Source: $SourceDir" -ForegroundColor Gray
Write-Host "[*] Target: $TargetDir" -ForegroundColor Gray

if (-not (Test-Path $TargetParent)) {
    New-Item -ItemType Directory -Path $TargetParent -Force | Out-Null
}

if (Test-Path $TargetDir) {
    Write-Host "[*] Removing previous link/directory..." -ForegroundColor Yellow
    cmd /c "rmdir `"$TargetDir`"" 2>$null
    if (Test-Path $TargetDir) {
        Remove-Item -Recurse -Force $TargetDir
    }
}

Write-Host "[*] Creating link to Antigravity plugins..." -ForegroundColor Cyan
$junctionResult = cmd /c "mklink /J `"$TargetDir`" `"$SourceDir`"" 2>&1

if (Test-Path (Join-Path $TargetDir "plugin.json")) {
    Write-Host "[OK] Plugin linked successfully!" -ForegroundColor Green
} else {
    Write-Host "[!] Symlink failed, falling back to copy..." -ForegroundColor Yellow
    Copy-Item -Path $SourceDir -Destination $TargetDir -Recurse -Force
    Write-Host "[OK] Plugin copied successfully!" -ForegroundColor Green
}

Write-Host ""
Write-Host "=======================================================" -ForegroundColor Green
Write-Host "  Installation Completed Successfully!" -ForegroundColor Green
Write-Host "=======================================================" -ForegroundColor Green
Write-Host "Open Antigravity -> Customizations -> Installed tab to verify." -ForegroundColor White
