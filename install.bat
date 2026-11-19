@echo off
setlocal enabledelayedexpansion

echo =======================================================
echo   Antigravity Usage ^& Model Monitor - Installer
echo =======================================================
echo.

set "SOURCE_DIR=%~dp0"
:: Remove trailing backslash
if "%SOURCE_DIR:~-1%"=="\" set "SOURCE_DIR=%SOURCE_DIR:~0,-1%"

set "TARGET_PARENT=%USERPROFILE%\.gemini\config\plugins"
set "TARGET_DIR=%TARGET_PARENT%\antigravity-usage-monitor"

echo [*] Source directory: "%SOURCE_DIR%"
echo [*] Target plugin directory: "%TARGET_DIR%"
echo.

if not exist "%TARGET_PARENT%" (
    echo [*] Creating plugins directory...
    mkdir "%TARGET_PARENT%" 2>nul
)

if exist "%TARGET_DIR%" (
    echo [*] Removing previous installation/link...
    rmdir "%TARGET_DIR%" 2>nul
    if exist "%TARGET_DIR%" (
        rd /s /q "%TARGET_DIR%" 2>nul
    )
)

echo [*] Creating directory junction (symlink)...
mklink /J "%TARGET_DIR%" "%SOURCE_DIR%" >nul 2>&1

if exist "%TARGET_DIR%\plugin.json" (
    echo [OK] Junction created successfully!
) else (
    echo [!] Junction failed, falling back to direct copy...
    xcopy /E /I /Y /Q "%SOURCE_DIR%" "%TARGET_DIR%" >nul
    if exist "%TARGET_DIR%\plugin.json" (
        echo [OK] Files copied successfully!
    ) else (
        echo [ERROR] Installation failed. Please check permissions.
        pause
        exit /b 1
    )
)

echo.
echo =======================================================
echo   Installation Complete!
echo =======================================================
echo.
echo Next steps:
echo  1. Open Antigravity.
echo  2. Go to 'Customizations' on the left sidebar.
echo  3. Select the 'Installed' tab.
echo  4. Ensure 'Antigravity Usage ^& Model Monitor' is enabled.
echo  5. In your conversation, open the top-right three-dot menu (:)
echo     and click 'Usage Monitor' under Extensions to open it beside your chatbox!
echo.
echo Press any key to exit...
pause >nul
