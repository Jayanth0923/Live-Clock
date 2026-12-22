# Live Clock

A minimalist, lightweight live digital clock wallpaper for Windows — shipped as both a **standalone desktop app (`LiveClockApp.exe`)** that renders behind your desktop icons and a **zero-dependency offline web wallpaper (`index.html`)**.

## Highlights

- **Deep black aesthetic** — pure `#000000` canvas with an ultra-subtle radial vignette that tracks the clock position.
- **Bold DIN-style typography** — native Windows `Bahnschrift` (`tabular-nums`, lining numerals, no dotted `0`) paired with `Segoe UI Variable Text` / `Segoe UI`.
- **Full inline `HH : MM : SS`** — matching blinking glowing accent `:` colons between hours, minutes, and seconds (seconds toggleable).
- **Per-digit rolling animations** — smooth, clipped vertical roll transitions that animate only the digits that change, synced strictly to each second boundary.
- **Borderless weekday & date line** — clean uppercase text with a glowing accent underline beneath the current weekday.
- **Windows 10 & Windows 11 24H2+/25H2 compatible** — automatically handles both the legacy `WorkerW` sibling layout and the raised-desktop `Progman` child hierarchy.
- **Low idle overhead** — no `requestAnimationFrame` / `CompositionTarget.Rendering` loops, automatic pause when fullscreen/maximized apps cover the primary monitor or when running on battery.
- **100% offline & privacy-first** — no telemetry, no CDN links, no network requests, and no administrator rights required.

---

## Download & Run (Windows)

Grab the latest standalone executable from the **[Releases](https://github.com/Jayanth0923/Live-Clock/releases)** page:

1. Download **`LiveClockApp-win-x64.exe`** from the latest release.
2. Double-click to run — it is a **self-contained single-file build**, so no .NET installation is required.
3. Look for the clock icon in the Windows system tray (click **`^`** next to the taskbar clock if hidden). Right-click it to customize settings or exit.

> **Note:** Because the executable is not code-signed, Windows SmartScreen may show an *"Unknown publisher"* prompt on first run. Click **More info → Run anyway** if you trust the download.

### Web Wallpaper Option (`index.html`)

For browsers or web-based wallpaper hosts, download or open [index.html](index.html) directly. All CSS and JavaScript are inlined, settings persist in `localStorage`, and a subtle gear icon appears in the bottom-right corner on hover.

---

## System Tray Controls (`LiveClockApp.exe`)

| Control | Options | Default |
| --- | --- | --- |
| **12-Hour Format** | `12h` / `24h` | `24h` |
| **Show Seconds** | On / Off | On |
| **Show Date** | On / Off | On |
| **Position** | `Center`, `Right`, `Bottom-Right` | `Right` |
| **Size** | `70%`, `85%`, `100%`, `120%`, `140%` | `100%` |
| **Accent Color** | Crimson `#FF1F3A`, Ice White, Cyan, Amber, Emerald | Crimson `#FF1F3A` |
| **Pause when fullscreen/maximized** | On / Off | On |
| **Pause on battery** | On / Off | On |
| **Start with Windows** | Adds/removes `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run` | Off |
| **Exit** | Cleanly detaches and closes the wallpaper window | — |

Settings are saved automatically to:

```text
%AppData%\LiveClockWallpaper\settings.json
```

---

## How Desktop Layering Works

1. Sends message `0x052C` to `Progman` via `SendMessageTimeout` to initialize the wallpaper layer.
2. **Windows 11 24H2 / 25H2 (raised desktop)**: Creates a plain Win32 `WS_EX_LAYERED` child host window (`LWA_ALPHA = 255`) under `Progman`, Z-orders it between `SHELLDLL_DefView` (above) and `WorkerW` (below), and embeds the opaque ClearType WPF `ClockWindow` inside it. *(WPF's `HwndWrapper` rejects adding `WS_EX_LAYERED` post-creation, so the Win32 host guarantees proper DWM compositing.)*
3. **Windows 10 / older Windows 11**: Parents `ClockWindow` directly to the empty top-level `WorkerW` sibling behind `SHELLDLL_DefView`.
4. Uses `WorkingArea` insets so `Bottom-Right` stays clear of the Windows taskbar across DPI scaling levels (100%–200%+).
5. Runs a lightweight watchdog and handles `TaskbarCreated` so the clock stays behind desktop icons after theme/wallpaper changes or Explorer restarts.

---

## Build From Source

See [REQUIREMENTS.md](REQUIREMENTS.md) for full end-user and developer prerequisites.

```powershell
# Run directly
dotnet run -c Release --project LiveClockApp

# Build Release binary
dotnet build LiveClockApp\LiveClockApp.csproj -c Release

# Publish self-contained single-file Windows x64 executable
dotnet publish LiveClockApp\LiveClockApp.csproj -c Release -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o publish
```

---

## Repository Structure

```text
Live-Clock/
├── index.html                  # Standalone offline HTML/CSS/JS clock wallpaper
├── LiveClockApp/               # Native C# + WPF Windows desktop app (net10.0-windows)
│   ├── LiveClockApp.csproj
│   ├── app.manifest            # PerMonitorV2 DPI awareness manifest
│   ├── App.xaml / App.xaml.cs  # Single-instance mutex, tray icon & context menu
│   ├── ClockWindow.xaml/.cs    # Clock UI, digit roll animations, timers & pause logic
│   ├── DesktopLayerHelper.cs   # Win10 WorkerW + Win11 24H2+/25H2 Progman layering
│   ├── NativeMethods.cs        # Win32 P/Invoke definitions
│   └── Settings.cs             # JSON persistence & HKCU startup manager
├── REQUIREMENTS.md             # End-user and developer requirements
├── README.md
└── LICENSE                     # MIT License
```

---

## Uninstall / Reset

1. Right-click the tray icon and uncheck **Start with Windows** (if enabled).
2. Right-click the tray icon and click **Exit**.
3. Delete `LiveClockApp-win-x64.exe` and (optionally) remove `%AppData%\LiveClockWallpaper\`.

---

## License

Released under the [MIT License](LICENSE) © 2026 Mudduluru Jayanth.
