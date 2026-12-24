# Live Clock

A clean, lightweight live digital clock wallpaper for Windows. It runs quietly behind your desktop icons, automatically adapts to your Windows Light/Dark theme, and lets you customize everything from a modern built-in Settings window.

No browser host, no ads, no internet connection, and no admin rights required.

---

## Features

- **Matches your Windows theme automatically** — deep black background with white digits in Dark mode, crisp white background with black digits in Light mode (accent defaults to `#FF000D`, fully customizable).
- **Clean, bold clock design** — `Bahnschrift` default font with a system font picker, smooth rolling digit animations, optional seconds, optional blinking `:`, and accent-colored `AM`/`PM`.
- **Modern Settings window** — click the system tray icon (or Desktop shortcut) to adjust format (`12h`/`24h`), seconds, blinking `:`, date, position (`Center`, `Right`, `Bottom-Right`), size, font, colors, custom background image, and startup behavior with live preview.
- **Runs at startup** — launches silently in the background every time you sign in to Windows (can be toggled off anytime).
- **Works on Windows 10 & Windows 11 (including 24H2 / 25H2)** — layers properly behind desktop icons with low idle usage.
- **Includes an offline web version** (`index.html`) for browsers or web wallpaper hosts.

---

## Download & Install

Get the latest version from the **[Releases](https://github.com/Jayanth0923/Live-Clock/releases/latest)** page:

- **Installer (recommended):** Download **`LiveClockSetup.exe`**, run it, pick your options, and click **Install**. *(No .NET installation or admin rights needed.)*
- **Portable:** Download **`LiveClockApp-win-x64.exe`** and run it directly.
- **Web wallpaper:** Download or open **`index.html`** in any modern browser.

> Because the executables are unsigned, Windows SmartScreen may show an *"Unknown publisher"* warning on first launch. Click **More info → Run anyway** if you trust the download.

### Uninstall
Go to **Windows Settings → Apps → Installed apps → Live Clock Wallpaper → Uninstall**.

---

## Repository Contents

- `LiveClockApp/` — Windows desktop wallpaper app & Settings window (`C# / WPF`, `net10.0-windows`)
- `LiveClockSetup/` — Per-user Windows installer (`LiveClockSetup.exe`)
- `assets/` — Minimal app icon (`app-icon.png`, `app-icon.ico`)
- `index.html` — Standalone offline HTML/CSS/JS clock wallpaper
- `REQUIREMENTS.md` — System and build prerequisites
- `LICENSE` — MIT License

---

## Build From Source

Requires Windows 10/11 and the **.NET 10 SDK** (see [REQUIREMENTS.md](REQUIREMENTS.md)).

```powershell
# Run the desktop app
dotnet run -c Release --project LiveClockApp

# Publish self-contained LiveClockApp.exe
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

## Contributing

Live Clock is an **open-source project**. If you have an idea, spot a bug, or want to build new features, feel free to **fork this repository, open an issue, or submit a pull request** — contributions are always welcome!

---

## License

Licensed under the [MIT License](LICENSE) — Copyright (c) 2026 Mudduluru Jayanth.

---

Developed by [FerryPot Studio](https://ferrypot.in/)
