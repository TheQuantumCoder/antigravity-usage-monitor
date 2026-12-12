$ErrorActionPreference = "Stop"

$Root = $PSScriptRoot
$FxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$Csc = Join-Path $FxDir "csc.exe"
$WpfDir = Join-Path $FxDir "WPF"

if (-not (Test-Path $Csc)) {
    throw "csc.exe not found at $Csc"
}

$DistDir = Join-Path $Root "dist"
$StageDir = Join-Path $DistDir "_stage"
if (Test-Path $StageDir) { Remove-Item -Recurse -Force $StageDir }
New-Item -ItemType Directory -Path $DistDir -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $StageDir "plugin") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $StageDir "widget") -Force | Out-Null

$WpfRefs = @(
    "/r:$WpfDir\PresentationFramework.dll",
    "/r:$WpfDir\PresentationCore.dll",
    "/r:$WpfDir\WindowsBase.dll",
    "/r:$FxDir\System.Xaml.dll"
)

$IconPath = Join-Path $Root "assets\logo.ico"

Write-Host "[1/4] Compiling AntigravityWidget.exe..." -ForegroundColor Cyan
$WidgetExe = Join-Path $StageDir "widget\AntigravityWidget.exe"
& $Csc /nologo /target:winexe /optimize+ "/win32icon:$IconPath" /out:"$WidgetExe" @WpfRefs `
    "/r:$FxDir\System.Drawing.dll" `
    "/r:$FxDir\System.Windows.Forms.dll" `
    "/r:$FxDir\System.Web.Extensions.dll" `
    (Join-Path $Root "desktop-widget\AntigravityWidget.cs")
if ($LASTEXITCODE -ne 0) { throw "Failed to compile AntigravityWidget.exe" }

Copy-Item $WidgetExe (Join-Path $Root "desktop-widget\AntigravityWidget.exe") -Force

Write-Host "[2/4] Compiling Uninstall.exe..." -ForegroundColor Cyan
$UninstallExe = Join-Path $StageDir "Uninstall.exe"
& $Csc /nologo /target:winexe /optimize+ "/win32icon:$IconPath" /out:"$UninstallExe" @WpfRefs `
    "/r:$FxDir\System.Drawing.dll" `
    (Join-Path $Root "installer\Uninstall.cs")
if ($LASTEXITCODE -ne 0) { throw "Failed to compile Uninstall.exe" }

Write-Host "[3/4] Packaging payload.zip..." -ForegroundColor Cyan
$PluginStage = Join-Path $StageDir "plugin"
Copy-Item (Join-Path $Root "plugin.json") $PluginStage -Force
Copy-Item (Join-Path $Root "README.md") $PluginStage -Force
Copy-Item (Join-Path $Root "assets") $PluginStage -Recurse -Force
Copy-Item (Join-Path $Root "sidecars") $PluginStage -Recurse -Force
Copy-Item (Join-Path $Root "skills") $PluginStage -Recurse -Force

Add-Type -AssemblyName System.IO.Compression.FileSystem
$PayloadZip = Join-Path $StageDir "payload.zip"
$PayloadSrc = Join-Path $StageDir "payload_src"
New-Item -ItemType Directory -Path $PayloadSrc -Force | Out-Null
Move-Item (Join-Path $StageDir "plugin") (Join-Path $PayloadSrc "plugin")
Move-Item (Join-Path $StageDir "widget") (Join-Path $PayloadSrc "widget")
[System.IO.Compression.ZipFile]::CreateFromDirectory($PayloadSrc, $PayloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host "[4/4] Compiling AntigravityUsageMonitor-Setup.exe..." -ForegroundColor Cyan
$SetupExe = Join-Path $DistDir "AntigravityUsageMonitor-Setup.exe"
& $Csc /nologo /target:winexe /optimize+ "/win32icon:$IconPath" /out:"$SetupExe" @WpfRefs `
    "/r:$FxDir\System.Drawing.dll" `
    "/r:$FxDir\System.IO.Compression.dll" `
    "/r:$FxDir\System.IO.Compression.FileSystem.dll" `
    "/r:Microsoft.CSharp.dll" `
    "/res:$PayloadZip,payload.zip" `
    "/res:$UninstallExe,Uninstall.exe" `
    (Join-Path $Root "installer\Setup.cs")
if ($LASTEXITCODE -ne 0) { throw "Failed to compile AntigravityUsageMonitor-Setup.exe" }

Remove-Item -Recurse -Force $StageDir
Write-Host "[OK] Build complete: $SetupExe" -ForegroundColor Green
