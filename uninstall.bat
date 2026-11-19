@echo off
set "TARGET_DIR=%USERPROFILE%\.gemini\config\plugins\antigravity-usage-monitor"

echo [*] Removing Antigravity Usage Monitor from plugins...
if exist "%TARGET_DIR%" (
    rmdir "%TARGET_DIR%" 2>nul
    if exist "%TARGET_DIR%" (
        rd /s /q "%TARGET_DIR%" 2>nul
    )
    echo [OK] Uninstalled successfully. (Source files in E:\ are untouched)
) else (
    echo [!] Plugin was not installed.
)
pause
