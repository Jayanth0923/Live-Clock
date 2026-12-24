using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace LiveClockApp;

public enum ClockPosition
{
    Center,
    Right,
    BottomRight
}

public enum BackgroundMode
{
    Solid,
    Image
}

public sealed class ClockSettings
{
    public bool Use12Hour { get; set; } = true;
    public bool ShowSeconds { get; set; } = false;
    public bool BlinkColon { get; set; } = true;
    public bool ShowDate { get; set; } = true;
    public ClockPosition Position { get; set; } = ClockPosition.Center;
    public int ScalePercent { get; set; } = 100;
    public string AccentHex { get; set; } = "#FF000D";
    public bool FollowSystemColors { get; set; } = true;
    public string TextHex { get; set; } = "#FFFFFF";
    public string BackgroundHex { get; set; } = "#000000";
    public string FontFamilyName { get; set; } = "Bahnschrift";
    public BackgroundMode BackgroundMode { get; set; } = BackgroundMode.Solid;
    public string BackgroundImagePath { get; set; } = string.Empty;
    public bool PauseWhenFullscreenOrMaximized { get; set; } = true;
    public bool PauseOnBattery { get; set; } = false;
    public bool StartWithWindows { get; set; } = true;

    public static readonly int[] AllowedScales = [70, 85, 100, 120, 140];

    public static readonly (string Name, string Hex)[] AccentPresets =
    [
        ("Crimson", "#FF000D"),
        ("Ice White", "#E6EDF5"),
        ("Cyan", "#22D3EE"),
        ("Amber", "#F59E0B"),
        ("Emerald", "#10B981")
    ];

    public void ApplySystemBaseColors(bool isDark)
    {
        if (isDark)
        {
            BackgroundHex = "#000000";
            TextHex = "#FFFFFF";
        }
        else
        {
            BackgroundHex = "#FFFFFF";
            TextHex = "#000000";
        }
    }

    public static ClockSettings CreateDefault()
    {
        var defaults = new ClockSettings();
        defaults.ApplySystemBaseColors(SystemThemeHelper.IsSystemDarkMode());
        return defaults;
    }

    public void Normalize()
    {
        ScalePercent = Math.Clamp(ScalePercent, 65, 140);

        if (!Enum.IsDefined(Position))
        {
            Position = ClockPosition.Center;
        }

        if (!Enum.IsDefined(BackgroundMode))
        {
            BackgroundMode = BackgroundMode.Solid;
        }

        AccentHex = NormalizeHex(AccentHex, "#FF000D");
        TextHex = NormalizeHex(TextHex, "#FFFFFF");
        BackgroundHex = NormalizeHex(BackgroundHex, "#000000");

        if (string.IsNullOrWhiteSpace(FontFamilyName))
        {
            FontFamilyName = "Bahnschrift";
        }
        else
        {
            FontFamilyName = FontFamilyName.Trim();
        }

        if (BackgroundImagePath is null)
        {
            BackgroundImagePath = string.Empty;
        }
        else if (BackgroundImagePath.Length > 0 && !File.Exists(BackgroundImagePath))
        {
            BackgroundImagePath = string.Empty;
            if (BackgroundMode == BackgroundMode.Image)
            {
                BackgroundMode = BackgroundMode.Solid;
            }
        }
    }

    public static string NormalizeHex(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        string trimmed = value.Trim();
        if (trimmed.Length != 7 || trimmed[0] != '#') return fallback;
        for (int i = 1; i < 7; i++)
        {
            if (!Uri.IsHexDigit(trimmed[i])) return fallback;
        }
        return trimmed.ToUpperInvariant();
    }

    public ClockSettings Clone() => (ClockSettings)MemberwiseClone();
}

public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string SettingsDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "LiveClockWallpaper");

    public static string SettingsFilePath { get; } = Path.Combine(SettingsDirectory, "settings.json");

    public static ClockSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                ClockSettings? loaded = JsonSerializer.Deserialize<ClockSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.Normalize();
                    if (loaded.FollowSystemColors)
                    {
                        loaded.ApplySystemBaseColors(SystemThemeHelper.IsSystemDarkMode());
                    }
                    // Keep startup setting synced if already registered; otherwise honor saved flag.
                    if (StartupManager.IsEnabled())
                    {
                        loaded.StartWithWindows = true;
                    }
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults on unreadable or corrupted settings.
        }

        return ClockSettings.CreateDefault();
    }

    public static void Save(ClockSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(SettingsFilePath, json);
        }
        catch
        {
            // Ignore write errors (e.g., restricted profile directories).
        }
    }
}

public static class StartupManager
{
    public const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    public const string UninstallKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\LiveClockWallpaper";
    public const string ValueName = "LiveClockWallpaper";

    public static string DefaultInstallDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        "LiveClockWallpaper");

    public static bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            object? value = key?.GetValue(ValueName);
            return value is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch
        {
            return false;
        }
    }

    public static string? GetRegisteredCommand()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(ValueName) as string;
        }
        catch
        {
            return null;
        }
    }

    public static bool SetEnabled(bool enabled)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (key is null) return false;

            if (enabled)
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath)) return false;

                key.SetValue(ValueName, $"\"{exePath}\" --startup");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Ensures the Run entry points to the current executable when StartWithWindows is enabled.
    /// </summary>
    public static void EnsureSynced(bool shouldBeEnabled)
    {
        if (!shouldBeEnabled)
        {
            return;
        }

        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        string expected = $"\"{exePath}\" --startup";
        string? current = GetRegisteredCommand();
        if (!string.Equals(current, expected, StringComparison.OrdinalIgnoreCase))
        {
            SetEnabled(true);
        }
    }

    public static void PerformUninstall()
    {
        SetEnabled(false);

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false);
        }
        catch { }

        try
        {
            string desktopShortcut = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "Live Clock.lnk");
            if (File.Exists(desktopShortcut)) File.Delete(desktopShortcut);

            string startMenuShortcut = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                "Live Clock.lnk");
            if (File.Exists(startMenuShortcut)) File.Delete(startMenuShortcut);
        }
        catch { }

        try
        {
            if (Directory.Exists(SettingsStore.SettingsDirectory))
            {
                Directory.Delete(SettingsStore.SettingsDirectory, recursive: true);
            }
        }
        catch { }

        // Schedule self-deletion of the install directory after this process exits.
        try
        {
            string? exeDir = Path.GetDirectoryName(Environment.ProcessPath);
            if (!string.IsNullOrWhiteSpace(exeDir) &&
                exeDir.StartsWith(DefaultInstallDirectory, StringComparison.OrdinalIgnoreCase))
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{exeDir}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                };
                System.Diagnostics.Process.Start(psi);
            }
        }
        catch { }
    }
}
