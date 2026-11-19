# Antigravity Usage & Model Monitor - PowerShell Installer
$ErrorActionPreference = "Stop"

Write-Host "=======================================================" -ForegroundColor Cyan
Write-Host "  Antigravity Usage & Model Monitor - Installer" -ForegroundColor Cyan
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
    Write-Host "[*] Refreshing plugin files..." -ForegroundColor Yellow
    Remove-Item -Recurse -Force $TargetDir
}

Write-Host "[*] Copying plugin to Antigravity directory..." -ForegroundColor Cyan
robocopy "$SourceDir" "$TargetDir" /MIR /XD .git node_modules /XF install.bat install.ps1 uninstall.bat /R:1 /W:1 | Out-Null

if (Test-Path (Join-Path $TargetDir "plugin.json")) {
    Write-Host "[OK] Plugin installed and registered successfully!" -ForegroundColor Green
} else {
    Write-Host "[ERROR] Installation failed. Check permissions." -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "=======================================================" -ForegroundColor Green
Write-Host "  Installation Completed Successfully!" -ForegroundColor Green
Write-Host "=======================================================" -ForegroundColor Green
Write-Host "Open Antigravity -> Customizations -> Installed tab to see it!" -ForegroundColor White
