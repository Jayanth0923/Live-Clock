# Requirements

## 1. End-User Requirements (Release `.exe`)

For running the pre-built **`LiveClockApp-win-x64.exe`** from [GitHub Releases](https://github.com/Jayanth0923/Live-Clock/releases):

| Requirement | Details |
| --- | --- |
| **Operating System** | Windows 10 (1809 / build 17763 or later) or Windows 11 (including 24H2 & 25H2) |
| **Architecture** | 64-bit (`x64`) |
| **.NET Runtime** | **Not required** (self-contained single-file release build) |
| **Permissions** | Standard user account — **no administrator rights needed** |
| **Display & DPI** | Scales cleanly from 100% to 200%+ DPI (Per-Monitor V2 DPI aware) |
| **Internet** | **Not required** (works completely offline) |
| **RAM / Disk** | ~160–200 MB RAM typical while running; ~60–80 MB disk for the single-file `.exe` |

### Fonts (Built Into Windows)

No external font installation or CDN access is required. The app uses system fonts installed with Windows 10/11:

- **Clock digits:** `Bahnschrift` (falls back to `Segoe UI Variable Display`, `Segoe UI`)
- **Date & weekday:** `Segoe UI Variable Text` (falls back to `Segoe UI`)

---

## 2. Offline Web Wallpaper Requirements (`index.html`)

- Any modern desktop browser (Microsoft Edge, Google Chrome, Mozilla Firefox) or web-based wallpaper host.
- Zero external libraries, zero build step, zero internet access required.
- Optional: `localStorage` enabled to persist settings across reloads.

---

## 3. Developer / Build-From-Source Requirements

If you want to modify or compile `LiveClockApp` yourself:

| Tool / SDK | Version |
| --- | --- |
| **OS** | Windows 10 or Windows 11 |
| **.NET SDK** | **.NET 10 SDK** (`net10.0-windows`) — check with `dotnet --list-sdks` |
| **Frameworks** | WPF & Windows Forms (included with the .NET 10 Windows Desktop SDK; zero extra NuGet packages) |
| **Shell** | PowerShell 5.1+ / PowerShell 7+ or Visual Studio 2022/2026 |

---

## 4. Known Notes & Limitations

- **Unsigned binary:** Windows SmartScreen may warn on the first launch of a downloaded `.exe`; choose **More info → Run anyway** if you trust the release asset.
- **Primary monitor:** The desktop wallpaper window currently targets the primary display and positions relative to its `WorkingArea` (keeping `Bottom-Right` clear of the taskbar).
- **Hidden tray icon:** On Windows 11, newly added tray icons appear inside the **`^`** overflow menu until dragged onto the taskbar.
- **Startup entry:** Enabling **Start with Windows** writes a quoted executable path to `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run` under the value name `LiveClockWallpaper`.
- **Single instance:** Only one instance can run at a time (enforced via a named mutex).
