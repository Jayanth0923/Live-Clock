# Live Clock

A minimalist, lightweight live digital clock wallpaper for Windows — shipped as a **self-contained Windows Installer (`LiveClockSetup.exe`)**, a **portable desktop app (`LiveClockApp-win-x64.exe`)**, and a **zero-dependency offline web wallpaper (`index.html`)**.

## Highlights

- **Pure black hero design** — flat `#000000` canvas, bold DIN-style `Bahnschrift` numerals (`tabular-nums`, lining numerals, no dotted `0`), vivid circular `#FF000D` `:` dots centered against the digits, baseline-aligned crisp white `AM`/`PM`, and centered uppercase **`TUESDAY - 22 DECEMBER 2026`** with a solid red underline bar.
- **Standalone Settings Window** — left-click the system tray icon (or use the Desktop shortcut) to open a dark, modern settings app with instant live preview:
  - Background color picker **or** custom local background image
  - Clock text color picker & accent color presets / custom picker
  - `12h` / `24h`, show/hide seconds (full inline `HH : MM : SS`), show/hide date
  - Position presets (`Center`, `Right`, `Bottom-Right`) & size slider (`65%`–`140%`)
  - Pause when fullscreen/maximized, pause on battery, **Start automatically with Windows**
- **Windows Setup Wizard (`LiveClockSetup.exe`)** — per-user installer (no admin rights required) with License Agreement, auto-startup enabled by default, Desktop & Start Menu shortcuts, and clean **Windows Settings → Apps → Installed apps** uninstall support.
- **Per-digit rolling animations** — smooth clipped vertical roll transitions synced strictly to each second boundary.
- **Windows 10 & Windows 11 24H2+/25H2 compatible** — automatically handles both the legacy `WorkerW` sibling layout and the raised-desktop `Progman` layered child host.
- **100% offline & privacy-first** — no telemetry, no CDN links, no network requests, and no administrator rights required.

---

## Download & Install (Windows)

Grab the latest release from the **[Releases](https://github.com/Jayanth0923/Live-Clock/releases/latest)** page:

### Option 1: Installer (Recommended)
1. Download **`LiveClockSetup.exe`** from the latest release.
2. Double-click it, accept the license agreement, choose your options (auto-start on Windows sign-in is enabled by default), and click **Install**.
3. Click the clock icon in the system tray (under **`^`** if hidden) or the **Live Clock** Desktop shortcut anytime to open Settings.

### Option 2: Portable Executable
1. Download **`LiveClockApp-win-x64.exe`** and run it directly — no .NET runtime required.
2. Right-click or left-click the tray icon to customize settings or exit.

> **Note:** Because the executables are not code-signed, Windows SmartScreen may show an *"Unknown publisher"* prompt on first run. Click **More info → Run anyway** if you trust the download.

### Option 3: Offline Web Wallpaper (`index.html`)
Open [index.html](index.html) in any modern browser or web-based wallpaper host. Hover the bottom-right corner to reveal the settings gear icon (persisted in `localStorage`).

---

## Settings & Controls

| Control | Options | Default |
| --- | --- | --- |
| **Time Format** | `12h` / `24h` | `12h` |
| **Show Seconds** | On / Off | Off |
| **Show Date** | On / Off | On |
| **Position** | `Center`, `Right`, `Bottom-Right` | `Center` |
| **Size** | `65%`–`140%` slider | `100%` |
| **Accent Color** | Crimson `#FF000D`, Ice White, Cyan, Amber, Emerald, or custom | Crimson `#FF000D` |
| **Clock Text Color** | Any hex color | `#FFFFFF` |
| **Background** | Solid color picker or custom local image | `#000000` |
| **Pause when fullscreen/maximized** | On / Off | On |
| **Pause on battery** | On / Off | On |
| **Start with Windows** | Syncs `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run` | On |

Settings are saved automatically to `%AppData%\LiveClockWallpaper\settings.json`.

---

## How Desktop Layering Works

1. Sends message `0x052C` to `Progman` via `SendMessageTimeout` to initialize the wallpaper layer.
2. **Windows 11 24H2 / 25H2 (raised desktop)**: Creates a plain Win32 `WS_EX_LAYERED` child host window (`LWA_ALPHA = 255`) under `Progman`, Z-orders it between `SHELLDLL_DefView` (above) and `WorkerW` (below), and embeds the opaque ClearType WPF `ClockWindow` inside it. *(WPF's `HwndWrapper` rejects adding `WS_EX_LAYERED` post-creation, so the Win32 host guarantees proper DWM compositing.)*
3. **Windows 10 / older Windows 11**: Parents `ClockWindow` directly to the empty top-level `WorkerW` sibling behind `SHELLDLL_DefView`.
4. Uses `WorkingArea` insets so `Bottom-Right` clears the taskbar across DPI scaling levels (100%–200%+), and monitors Explorer restarts (`TaskbarCreated`) to stay behind icons.

---

## Build From Source

See [REQUIREMENTS.md](REQUIREMENTS.md) for prerequisites.

```powershell
# Run app directly
dotnet run -c Release --project LiveClockApp

# Publish self-contained single-file LiveClockApp.exe
dotnet publish LiveClockApp\LiveClockApp.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none -p:DebugSymbols=false -o publish

# Publish self-contained LiveClockSetup.exe (embeds publish\LiveClockApp.exe)
dotnet publish LiveClockSetup\LiveClockSetup.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none -p:DebugSymbols=false -o publish\setup
```

---

## Repository Structure

```text
Live-Clock/
├── index.html                    # Standalone offline HTML/CSS/JS clock wallpaper
├── LiveClockApp/                 # Native C# + WPF desktop app (net10.0-windows)
│   ├── LiveClockApp.csproj
│   ├── app.manifest              # PerMonitorV2 DPI awareness manifest
│   ├── App.xaml / App.xaml.cs    # Single-instance mutex, wake event, tray & uninstall
│   ├── ClockWindow.xaml/.cs      # Clock UI, rolling digits, centered colons & pause logic
│   ├── SettingsWindow.xaml/.cs   # Standalone dark settings window
│   ├── DesktopLayerHelper.cs     # Win10 WorkerW + Win11 24H2+/25H2 Progman host
│   ├── NativeMethods.cs          # Win32 P/Invoke definitions
│   └── Settings.cs               # JSON persistence, HKCU startup & uninstall cleanup
├── LiveClockSetup/               # Per-user WPF Setup Wizard installer (net10.0-windows)
│   ├── LiveClockSetup.csproj
│   ├── app.manifest              # asInvoker + PerMonitorV2 DPI manifest
│   ├── App.xaml / App.xaml.cs
│   └── SetupWindow.xaml/.cs      # License, options, extract, shortcuts & registry setup
├── REQUIREMENTS.md
├── README.md
└── LICENSE                       # MIT License
```

---

## Uninstall

- **If installed via `LiveClockSetup.exe`**: Open **Windows Settings → Apps → Installed apps → Live Clock Wallpaper → Uninstall** (removes the startup entry, shortcuts, settings folder, and install directory cleanly).
- **If using portable `LiveClockApp-win-x64.exe`**: Uncheck **Start with Windows**, click **Exit Wallpaper**, and delete the `.exe` (and optionally `%AppData%\LiveClockWallpaper\`).

---

## License

Released under the [MIT License](LICENSE) © 2026 Mudduluru Jayanth.
