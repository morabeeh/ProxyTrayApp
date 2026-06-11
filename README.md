# ProxyTrayApp — System Tray Proxy Manager

A Windows Forms system-tray application that automatically switches your Internet
Explorer / Edge / system-wide proxy on and off depending on which network you're
connected to — and lets you manually override it with a right-click menu.

---

## Features

| Feature | Detail |
|---|---|
| **Auto mode** | Watches for network changes and sets proxy automatically (same logic as your old Worker Service) |
| **Force Ethernet / Proxy ON** | Manually enables the proxy and proxy-override list regardless of actual network state |
| **Force Wi-Fi / Proxy OFF** | Manually disables the proxy regardless of actual network state |
| **Coloured indicator** | Tray icon turns **green** when proxy is ON, **red** when OFF |
| **Balloon tip** | Double-click the tray icon for a quick status pop-up |
| **Single instance** | A second launch shows a message and exits — no duplicates |
| **Startup with Windows** | Optional — see "Auto-start on login" below |

---

## Project Structure

```
ProxyTrayApp/
├── ProxyTrayApp.csproj      ← WinForms, net8.0-windows
├── Program.cs               ← Entry point, single-instance mutex
├── TrayApplicationContext.cs← Tray icon + context menu + UI refresh
├── ProxyManager.cs          ← All proxy logic (detect, registry, WinINet)
├── ProxyMode.cs             ← Enum: Auto | ForceEthernet | ForceWifi
├── appsettings.json         ← Proxy server address + override list
└── network.ico              ← (Optional) your existing icon file
```

---

## Prerequisites

- **Windows 10 / 11**
- **.NET 8 SDK** — download from https://dotnet.microsoft.com/download/dotnet/8.0
  - Choose "SDK x64" for a 64-bit machine
  - Verify install: open a terminal and run `dotnet --version` (should show `8.x.x`)

---

## Step-by-Step Build

### 1 — Copy your icon

Copy your existing `network.ico` into the `ProxyTrayApp/` folder (same level as the `.csproj`).
If you skip this step the app still works — it generates a coloured circle as a fallback.

### 2 — Edit appsettings.json (if needed)

Open `appsettings.json` and confirm the values match your environment:

```json
{
  "ProxySettings": {
    "ProxyServer": "10.221.564.26:6090",
    "ProxyOverride": "10.*.*.*;sample.com;sample.alpha.org;"
  }
}
```

Change `ProxyServer` or `ProxyOverride` as required.

### 3 — Open a terminal in the project folder

```
cd C:\path\to\ProxyTrayApp
```

### 4 — Restore packages

```
dotnet restore
```

### 5 — Build (Debug — for testing)

```
dotnet build
```

Output lands in `bin\Debug\net8.0-windows\`.

### 6 — Publish (Release — for daily use)

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish\
```

This produces a single `ProxyTrayApp.exe` in `publish\` — copy that (plus
`appsettings.json` and `network.ico`) anywhere you like, e.g. `C:\Tools\ProxyTrayApp\`.

> **Why `--self-contained`?**  
> It bundles the .NET 8 runtime inside the exe so you don't need .NET installed
> on other machines. The file will be ~60 MB. If you only run it on your own
> machine and .NET 8 is already installed, you can drop `--self-contained true`
> for a much smaller output.

---

## Running the App

Double-click `ProxyTrayApp.exe`.  
The app has **no visible window** — look for the small circle icon in the
**system tray** (the hidden-icons area `^` next to the clock).

Right-click the icon to see the context menu:

```
✅ Proxy: ON   14:32:01  Ethernet connected — proxy ON
──────────────────────────────
🔄  Auto (detect network)      ✓
🖧  Force Ethernet / Proxy ON
📶  Force Wi-Fi / Proxy OFF
──────────────────────────────
❌  Exit
```

- The top line (greyed out) is a live status read-out.
- The checked item shows the current mode.
- Clicking a mode immediately applies it and ticks that item.

---

## Auto-Start on Windows Login (Optional)

### Method A — Startup folder (easiest, no admin needed)

1. Press **Win + R**, type `shell:startup`, press Enter.
2. Place a **shortcut** to `ProxyTrayApp.exe` in that folder.

### Method B — Task Scheduler (runs before desktop is fully loaded)

1. Open **Task Scheduler** → *Create Basic Task…*
2. Trigger: **At log on**
3. Action: **Start a program** → browse to `ProxyTrayApp.exe`
4. Check "Run with highest privileges" if registry writes ever fail.

### Method C — Registry Run key

Open **regedit**, navigate to:

```
HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Run
```

Add a new **String Value**:
- Name: `ProxyTrayApp`
- Value: `"C:\Tools\ProxyTrayApp\ProxyTrayApp.exe"`

---

## Customising SSIDs

Open `ProxyManager.cs` and edit the two arrays near the top of the class:

```csharp
// SSIDs that SHOULD have proxy enabled
private static readonly string[] TrustedSsids = { "SampleWifi1", "SampleWifi2" };

// SSIDs that should have proxy DISABLED
private static readonly string[] UntrustedSsids = { "SampleWifi3", "SampleWifi4" };
```

Rebuild after any change.

---

## Troubleshooting

| Symptom | Fix |
|---|---|
| Icon not visible in tray | Click the `^` chevron in the notification area; drag the icon out to pin it |
| "Already Running" message | Check Task Manager → Details for an existing `ProxyTrayApp.exe` |
| Proxy not switching | Run the exe as Administrator (right-click → Run as administrator) in case registry access is restricted |
| App disappears immediately | Check Windows Event Viewer → Windows Logs → Application for .NET errors |
| `dotnet` command not found | .NET 8 SDK not installed or not on PATH — re-install from microsoft.com |

---

## Migrating from the Old Worker Service

If your old app was installed as a Windows Service, remove it first:

```powershell
# Run as Administrator
sc stop ProxyAutomationService
sc delete ProxyAutomationService
```

Then install the new tray app via one of the auto-start methods above.
