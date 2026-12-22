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

public sealed class ClockSettings
{
    public bool Use12Hour { get; set; } = false;
    public bool ShowSeconds { get; set; } = true;
    public bool ShowDate { get; set; } = true;
    public ClockPosition Position { get; set; } = ClockPosition.Right;
    public int ScalePercent { get; set; } = 100;
    public string AccentHex { get; set; } = "#FF1F3A";
    public bool PauseWhenFullscreenOrMaximized { get; set; } = true;
    public bool PauseOnBattery { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;

    public static readonly int[] AllowedScales = [70, 85, 100, 120, 140];

    public static readonly (string Name, string Hex)[] AccentPresets =
    [
        ("Crimson", "#FF1F3A"),
        ("Ice White", "#E6EDF5"),
        ("Cyan", "#22D3EE"),
        ("Amber", "#F59E0B"),
        ("Emerald", "#10B981")
    ];

    public void Normalize()
    {
        if (!AllowedScales.Contains(ScalePercent))
        {
            ScalePercent = 100;
        }

        if (!Enum.IsDefined(Position))
        {
            Position = ClockPosition.Right;
        }

        if (!IsValidHexColor(AccentHex))
        {
            AccentHex = "#FF1F3A";
        }
        else
        {
            AccentHex = AccentHex.Trim().ToUpperInvariant();
        }
    }

    private static bool IsValidHexColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        string trimmed = value.Trim();
        if (trimmed.Length != 7 || trimmed[0] != '#') return false;
        for (int i = 1; i < 7; i++)
        {
            if (!Uri.IsHexDigit(trimmed[i])) return false;
        }
        return true;
    }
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
                    loaded.StartWithWindows = StartupManager.IsEnabled();
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults on unreadable or corrupted settings.
        }

        var defaults = new ClockSettings
        {
            StartWithWindows = StartupManager.IsEnabled()
        };
        return defaults;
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
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "LiveClockWallpaper";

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

                // When launched via `dotnet run`, ProcessPath points to the app host LiveClockApp.exe.
                key.SetValue(ValueName, $"\"{exePath}\"");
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
}
