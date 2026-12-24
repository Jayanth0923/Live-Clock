using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using Microsoft.Win32;

namespace LiveClockSetup;

public partial class SetupWindow : Window
{
    private const string AppVersion = "1.2.0";
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string UninstallKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\LiveClockWallpaper";
    private const string ValueName = "LiveClockWallpaper";

    private static readonly string[] BundledFiles =
    [
        "LiveClockApp.exe",
        "index.html",
        "README.md",
        "LICENSE"
    ];

    private readonly string _installDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        "LiveClockWallpaper");

    private readonly string _installedExePath;
    private bool _finished;

    public SetupWindow()
    {
        InitializeComponent();

        _installedExePath = Path.Combine(_installDir, "LiveClockApp.exe");
        InstallPathText.Text = _installDir;

        SystemThemeHelper.ApplyToWindow(this);
        SourceInitialized += (_, _) => SystemThemeHelper.ApplyTitleBarTheme(this, SystemThemeHelper.IsSystemDarkMode());
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        Closed += (_, _) => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            Dispatcher.BeginInvoke(() => SystemThemeHelper.ApplyToWindow(this));
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnLicenseClick(object sender, RoutedEventArgs e)
    {
        string text = "MIT License — Copyright (c) 2026 Mudduluru Jayanth\n\nFull license text is installed to LICENSE in the app folder.";
        try
        {
            using Stream? s = Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSE");
            if (s is not null)
            {
                using var reader = new StreamReader(s);
                text = reader.ReadToEnd();
            }
        }
        catch { }

        MessageBox.Show(this, text, "MIT License", MessageBoxButton.OK, MessageBoxImage.None);
    }

    private async void OnPrimaryClick(object sender, RoutedEventArgs e)
    {
        if (_finished)
        {
            Close();
            return;
        }

        await RunInstallAsync();
    }

    private async Task RunInstallAsync()
    {
        bool enableStartup = OptStartup.IsChecked == true;
        bool desktopShortcut = OptDesktopShortcut.IsChecked == true;
        bool startMenuShortcut = OptStartMenuShortcut.IsChecked == true;
        bool launchAfter = OptLaunchAfter.IsChecked == true;

        OptionsView.Visibility = Visibility.Collapsed;
        ProgressView.Visibility = Visibility.Visible;
        CancelBtn.Visibility = Visibility.Collapsed;
        LicenseLink.Visibility = Visibility.Collapsed;
        PrimaryBtn.IsEnabled = false;

        try
        {
            SetProgress(10, "Closing running instance…", string.Empty);
            await Task.Run(StopRunningInstances);

            for (int i = 0; i < BundledFiles.Length; i++)
            {
                string fileName = BundledFiles[i];
                double pct = 20 + ((i + 1.0) / BundledFiles.Length) * 50;
                SetProgress(pct, "Copying files…", fileName);
                await Task.Run(() => ExtractResource(fileName, Path.Combine(_installDir, fileName)));
            }

            SetProgress(78, "Updating settings…", "settings.json");
            await Task.Run(() => UpdateSettingsStartupFlag(enableStartup));

            SetProgress(86, "Registering with Windows…", enableStartup ? "Startup & Installed apps" : "Installed apps");
            await Task.Run(() => RegisterStartupAndUninstall(enableStartup));

            SetProgress(94, "Creating shortcuts…", string.Empty);
            await Task.Run(() =>
            {
                if (desktopShortcut)
                {
                    CreateShortcut(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Live Clock.lnk"),
                        _installedExePath,
                        "--settings",
                        "Live Clock Wallpaper");
                }

                if (startMenuShortcut)
                {
                    CreateShortcut(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Live Clock.lnk"),
                        _installedExePath,
                        "--settings",
                        "Live Clock Wallpaper");
                }
            });

            if (launchAfter)
            {
                SetProgress(98, "Starting Live Clock…", string.Empty);
                LaunchInstalledApp();
            }

            SetProgress(100, "Done", string.Empty);

            DoneText.Text = enableStartup
                ? $"Installed to {_installDir}\n\nAuto-start on Windows sign-in is enabled. Click the tray icon or Desktop shortcut anytime to open Settings."
                : $"Installed to {_installDir}\n\nClick the tray icon or Desktop shortcut anytime to open Settings.";

            ProgressView.Visibility = Visibility.Collapsed;
            DoneView.Visibility = Visibility.Visible;
            PrimaryBtn.Content = "Close";
            PrimaryBtn.IsEnabled = true;
            _finished = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Install failed:\n{ex.Message}", "Live Clock Setup", MessageBoxButton.OK, MessageBoxImage.Error);
            ProgressView.Visibility = Visibility.Collapsed;
            OptionsView.Visibility = Visibility.Visible;
            CancelBtn.Visibility = Visibility.Visible;
            LicenseLink.Visibility = Visibility.Visible;
            PrimaryBtn.IsEnabled = true;
        }
    }

    private void SetProgress(double value, string status, string detail)
    {
        ProgressBar.Value = value;
        StatusText.Text = status;
        DetailText.Text = detail;
    }

    private static void StopRunningInstances()
    {
        foreach (Process proc in Process.GetProcessesByName("LiveClockApp"))
        {
            try
            {
                proc.Kill();
                proc.WaitForExit(3000);
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }
    }

    private static void ExtractResource(string resourceName, string destinationPath)
    {
        string? dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        Assembly asm = Assembly.GetExecutingAssembly();
        using Stream? res = asm.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded file: {resourceName}");

        string tempPath = destinationPath + ".tmp";
        using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            res.CopyTo(fs);
        }

        File.Move(tempPath, destinationPath, overwrite: true);
    }

    private static void UpdateSettingsStartupFlag(bool enableStartup)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "LiveClockWallpaper");
            string file = Path.Combine(dir, "settings.json");
            Directory.CreateDirectory(dir);

            JsonObject obj;
            if (File.Exists(file))
            {
                JsonNode? parsed = JsonNode.Parse(File.ReadAllText(file));
                obj = parsed as JsonObject ?? new JsonObject();
            }
            else
            {
                obj = new JsonObject();
            }

            obj["StartWithWindows"] = enableStartup;
            File.WriteAllText(file, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void RegisterStartupAndUninstall(bool enableStartup)
    {
        using (RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true))
        {
            if (runKey is not null)
            {
                if (enableStartup)
                {
                    runKey.SetValue(ValueName, $"\"{_installedExePath}\" --startup");
                }
                else
                {
                    runKey.DeleteValue(ValueName, throwOnMissingValue: false);
                }
            }
        }

        using (RegistryKey? uninstallKey = Registry.CurrentUser.CreateSubKey(UninstallKeyPath, writable: true))
        {
            if (uninstallKey is not null)
            {
                uninstallKey.SetValue("DisplayName", "Live Clock Wallpaper");
                uninstallKey.SetValue("DisplayVersion", AppVersion);
                uninstallKey.SetValue("Publisher", "Mudduluru Jayanth");
                uninstallKey.SetValue("InstallLocation", _installDir);
                uninstallKey.SetValue("DisplayIcon", _installedExePath);
                uninstallKey.SetValue("UninstallString", $"\"{_installedExePath}\" --uninstall");
                uninstallKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                uninstallKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }
    }

    private void LaunchInstalledApp()
    {
        var psi = new ProcessStartInfo
        {
            FileName = _installedExePath,
            Arguments = "--settings",
            WorkingDirectory = _installDir,
            UseShellExecute = true
        };
        Process.Start(psi);
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string arguments, string description)
    {
        Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null) return;

        object? shell = Activator.CreateInstance(shellType);
        if (shell is null) return;

        try
        {
            dynamic wsh = shell;
            dynamic shortcut = wsh.CreateShortcut(shortcutPath);
            shortcut.TargetPath = targetPath;
            shortcut.Arguments = arguments;
            shortcut.WorkingDirectory = Path.GetDirectoryName(targetPath);
            shortcut.Description = description;
            shortcut.IconLocation = targetPath;
            shortcut.Save();
            Marshal.ReleaseComObject(shortcut);
        }
        finally
        {
            Marshal.ReleaseComObject(shell);
        }
    }
}
