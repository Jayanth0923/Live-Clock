# Requirements

## 1. End-User Requirements (Release Installer & Portable `.exe`)

For running **`LiveClockSetup.exe`** or **`LiveClockApp-win-x64.exe`** from [GitHub Releases](https://github.com/Jayanth0923/Live-Clock/releases):

| Requirement | Details |
| --- | --- |
| **Operating System** | Windows 10 (1809 / build 17763 or later) or Windows 11 (including 24H2 & 25H2) |
| **Architecture** | 64-bit (`x64`) |
| **.NET Runtime** | **Not required** (self-contained single-file release builds) |
| **Permissions** | Standard user account — **no administrator rights needed** (installs under `%LocalAppData%\Programs\LiveClockWallpaper`) |
| **Display & DPI** | Scales cleanly from 100% to 200%+ DPI (Per-Monitor V2 DPI aware) |
| **Internet** | **Not required** (works completely offline) |
| **RAM / Disk** | ~160–200 MB RAM while running; ~72 MB installed (`LiveClockApp.exe`), ~134 MB installer (`LiveClockSetup.exe`) |

### Fonts (Built Into Windows)

No external font installation or CDN access is required:

- **Clock digits & `AM`/`PM`:** `Bahnschrift` (falls back to `Segoe UI Variable Display`, `Segoe UI`)
- **Date line & Settings UI:** `Segoe UI Variable Text` / `Bahnschrift` (falls back to `Segoe UI`)

---

## 2. Offline Web Wallpaper Requirements (`index.html`)

- Any modern desktop browser (Microsoft Edge, Google Chrome, Mozilla Firefox) or web-based wallpaper host.
- Zero external libraries, zero build step, zero internet access required.
- Optional: `localStorage` enabled to persist settings across reloads.

---

## 3. Developer / Build-From-Source Requirements

If you want to modify or compile `LiveClockApp` or `LiveClockSetup` yourself:

| Tool / SDK | Version |
| --- | --- |
| **OS** | Windows 10 or Windows 11 |
| **.NET SDK** | **.NET 10 SDK** (`net10.0-windows`) — check with `dotnet --list-sdks` |
| **Frameworks** | WPF & Windows Forms (included with the .NET 10 Windows Desktop SDK; zero extra NuGet packages) |
| **Shell** | PowerShell 5.1+ / PowerShell 7+ or Visual Studio 2022/2026 |

---

## 4. Known Notes

- **Unsigned binaries:** Windows SmartScreen may warn on first launch of a downloaded `.exe`; choose **More info → Run anyway** if you trust the release asset.
- **Startup registration:** Enabled by default during setup under `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run\LiveClockWallpaper` pointing to `"<install-path>\LiveClockApp.exe" --startup`.
- **Clean uninstall:** `LiveClockSetup.exe` registers **Live Clock Wallpaper** under Windows Settings → Apps → Installed apps, calling `"LiveClockApp.exe" --uninstall`.
- **Hidden tray icon:** On Windows 11, newly added tray icons appear inside the **`^`** overflow menu until dragged onto the taskbar.
- **Single instance:** Enforced via a named mutex; launching `LiveClockApp.exe` again (or clicking the Desktop shortcut) opens the standalone Settings Window of the running instance.
