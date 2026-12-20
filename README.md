# Antigravity Usage & Model Monitor

A real-time, theme-adaptive usage monitor for **Google Antigravity** with an auxiliary side pane extension, a standalone Windows **WPF desktop widget**, and an integrated **Setup/Uninstall installer** — compiled natively with .NET Framework `csc.exe` and zero external NuGet dependencies.

## Features

- **Current Active Model** — Model name, context window size, provider badge, and reasoning mode.
- **5-Hour Limit & Countdown** — Live remaining quota percentage with a second-by-second refresh countdown.
- **Weekly Limit & Countdown** — Live remaining weekly quota with exact countdown (days/hours/minutes).
- **Multi-Group Switching** — One-click toggle between Google Gemini and Claude/GPT quota groups.
- **Account & Tier Overview** — Active plan tier and account summary.
- **Desktop Widget (`desktop-widget/AntigravityWidget.cs`)** — Standalone floating WPF widget that stays accessible outside the editor.
- **Chat Navigation Skill (`skills/usage-monitor/SKILL.md`)** — Quick sidecar pill trigger for opening the monitor beside the chatbox.

## Installation (Windows)

### Option 1: Download Prebuilt Installer
Download `AntigravityUsageMonitor-Setup.exe` from the [Releases](https://github.com/TheQuantumCoder/antigravity-usage-monitor/releases) page and run it to install the Antigravity plugin, optional desktop widget, shortcuts, startup entry, and uninstaller.

### Option 2: Build from Source
Requires Windows with .NET Framework 4.x (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`):

```powershell
git clone https://github.com/TheQuantumCoder/antigravity-usage-monitor.git
cd antigravity-usage-monitor
powershell -ExecutionPolicy Bypass -File .\build-installer.ps1
```

This builds:
- `desktop-widget/AntigravityWidget.exe`
- `dist/AntigravityUsageMonitor-Setup.exe`

## How to Open in Antigravity

1. Open **Antigravity**.
2. Go to **Customizations** in the left sidebar → select the **Installed** tab.
3. Ensure **Antigravity Usage & Model Monitor** is toggled **ON**.
4. In any conversation, open the **⋮** menu in the top right → choose **Usage Monitor** under **Extensions** (or invoke the `usage-monitor` skill).

## Project Structure

```text
├── build-installer.ps1       # Builds widget, uninstaller, payload zip, and Setup.exe
├── plugin.json               # Antigravity plugin manifest
├── assets/
│   ├── logo.ico              # Windows executable icon
│   └── logo.svg              # Extension logo
├── desktop-widget/
│   └── AntigravityWidget.cs  # Standalone WPF desktop widget
├── installer/
│   ├── Setup.cs              # Integrated Windows installer (embeds payload & uninstaller)
│   └── Uninstall.cs          # Clean Windows uninstaller
├── sidecars/
│   └── panel/
│       ├── sidecar.json      # Sidecar manifest for auxiliary pane
│       ├── package.json      # ES module declaration
│       ├── main.mjs          # Node.js backend connecting to Antigravity Language Server
│       ├── index.html        # Web UI
│       ├── styles.css        # Theme-adaptive CSS
│       └── app.js            # Live countdown ticker and refresh logic
└── skills/
    └── usage-monitor/
        └── SKILL.md          # Quick chat pill navigation skill
```

## Technical Details

- **Sidecar Backend**: Node.js sidecar managed by Antigravity's sidecar supervisor.
- **Language Server RPC**: Queries `RetrieveUserQuotaSummary`, `GetAvailableModels`, and `GetUserStatus` over local loopback HTTP.
- **Theming**: Uses native CSS variables (`--background`, `--content`, `--card`, `--foreground`, `--primary`, `--accent`) to adapt automatically to light and dark themes.
- **Auto-Sync**: Background refresh every 30 seconds with manual refresh support.
- **Packaging**: `build-installer.ps1` compiles all C# executables using the built-in .NET Framework 4.x compiler and embeds the plugin payload and uninstaller into `AntigravityUsageMonitor-Setup.exe`.

## License

Released under the [MIT License](LICENSE).
