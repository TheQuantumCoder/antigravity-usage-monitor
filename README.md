# Antigravity Usage & Model Monitor

A real-time, theme-adaptive UI extension for **Google Antigravity** that renders directly **beside your chatbox** in the auxiliary side pane.

It provides immediate visibility into:
- 🟢 **Current Active Model**: Model name (e.g. Gemini 3.8 Flash, Claude Sonnet 4.6), context window size, provider badge, and reasoning mode.
- ⏱️ **5-Hour Limit & Countdown**: Live remaining quota percentage with a second-by-second countdown until your 5-hour rolling capacity fully refreshes.
- 📅 **Weekly Limit & Countdown**: Live remaining weekly limit with exact countdown (days/hours/minutes).
- 🔄 **Multi-Group Switching**: One-click toggle between **Google Gemini Models** and **Claude & GPT Models**.
- 👤 **Account & Tier Overview**: Plan name (e.g. Pro Tier), user name, and token cost distribution notes.

---

## 🛡️ Safe From Windows Reinstalls & Formats

This repository is saved on your secondary drive:
`e:\Antigravity\antigravity-usage-monitor\`

Because it is located on `E:`, formatting your Windows `C:` drive or updating Antigravity will **never** delete your files.

### To Install or Reinstall Anytime:
Simply double-click `install.bat` (or run `./install.ps1`).
The script automatically links the extension into Antigravity's global plugin directory (`%USERPROFILE%\.gemini\config\plugins\antigravity-usage-monitor`).

---

## 🚀 How to Open in Antigravity

1. Open **Antigravity**.
2. Go to **Customizations** in the left sidebar &rarr; select the **Installed** tab.
3. Ensure **Antigravity Usage & Model Monitor** is toggled **ON**.
4. In any conversation, open the **⋮** (three-dot menu) in the top right &rarr; choose **Usage Monitor** under **Extensions**.
5. The extension will open docked right **beside your chatbox**!

---

## 📁 Repository Structure

```text
e:\Antigravity\antigravity-usage-monitor/
├── install.bat               # One-click Windows installer (run after reformat)
├── install.ps1               # PowerShell installer
├── uninstall.bat             # Clean uninstaller
├── plugin.json               # Plugin manifest
├── README.md                 # Documentation
├── assets/
│   └── logo.svg              # Extension logo
└── sidecars/
    └── panel/
        ├── sidecar.json      # Sidecar manifest for auxiliary pane
        ├── package.json      # ES module declaration
        ├── main.mjs          # Node.js backend connecting to Antigravity Language Server
        ├── index.html        # Web UI
        ├── styles.css        # Antigravity theme-adaptive CSS
        └── app.js            # Live countdown ticker and refresh logic
```

---

## 🔧 Technical Details

- **Backend**: Node.js Sidecar managed by Antigravity's Sidecar supervisor.
- **Language Server RPC**: Directly queries `RetrieveUserQuotaSummary`, `GetAvailableModels`, and `GetUserStatus` over local loopback HTTP.
- **Theming**: Uses native CSS variables (`--background`, `--content`, `--card`, `--foreground`, `--primary`, `--accent`) so it matches light and dark themes automatically.
- **Auto-Sync**: Background auto-refresh every 30 seconds with instant manual refresh button.
