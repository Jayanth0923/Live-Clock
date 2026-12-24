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
    private const string AppVersion = "1.1.0";
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string UninstallKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\LiveClockWallpaper";
    private const string ValueName = "LiveClockWallpaper";

    private readonly string _installDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        "LiveClockWallpaper");

    private readonly string _installedExePath;
    private int _step;

    public SetupWindow()
    {
        InitializeComponent();

        _installedExePath = Path.Combine(_installDir, "LiveClockApp.exe");
        InstallPathText.Text = _installDir;

        LicenseText.Text =
            "MIT License\n\n" +
            "Copyright (c) 2026 Mudduluru Jayanth\n\n" +
            "Permission is hereby granted, free of charge, to any person obtaining a copy " +
            "of this software and associated documentation files (the \"Software\"), to deal " +
            "in the Software without restriction, including without limitation the rights " +
            "to use, copy, modify, merge, publish, distribute, sublicense, and/or sell " +
            "copies of the Software, and to permit persons to whom the Software is " +
            "furnished to do so, subject to the following conditions:\n\n" +
            "The above copyright notice and this permission notice shall be included in all " +
            "copies or substantial portions of the Software.\n\n" +
            "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR " +
            "IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, " +
            "FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.\n\n" +
            "------------------------------------------------------------\n" +
            "INSTALLATION TERMS\n" +
            "------------------------------------------------------------\n" +
            "• Installs strictly per-user into %LocalAppData%\\Programs\\LiveClockWallpaper (no administrator rights needed).\n" +
            "• Optional auto-start registers HKCU\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run\\LiveClockWallpaper.\n" +
            "• 100% offline: no telemetry, no background network calls, no ads.\n" +
            "• Uninstall cleanly anytime from Windows Settings → Apps → Installed apps.";
    }

    private void OnAcceptChanged(object sender, RoutedEventArgs e)
    {
        if (_step == 0)
        {
            NextBtn.IsEnabled = AcceptTermsCheck.IsChecked == true;
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (_step == 1)
        {
            ShowStep(0);
        }
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (_step == 0)
        {
            ShowStep(1);
        }
        else if (_step == 1)
        {
            await RunInstallAsync();
        }
        else if (_step == 3)
        {
            Close();
        }
    }

    private void ShowStep(int step)
    {
        _step = step;
        StepLicense.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
        StepOptions.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
        StepProgress.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
        StepFinish.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;

        switch (step)
        {
            case 0:
                StepSubtitle.Text = "Step 1 of 3 — License Agreement";
                BackBtn.Visibility = Visibility.Collapsed;
                CancelBtn.Visibility = Visibility.Visible;
                NextBtn.Content = "Next";
                NextBtn.IsEnabled = AcceptTermsCheck.IsChecked == true;
                break;

            case 1:
                StepSubtitle.Text = "Step 2 of 3 — Installation Options";
                BackBtn.Visibility = Visibility.Visible;
                CancelBtn.Visibility = Visibility.Visible;
                NextBtn.Content = "Install";
                NextBtn.IsEnabled = true;
                break;

            case 2:
                StepSubtitle.Text = "Installing Live Clock…";
                BackBtn.Visibility = Visibility.Collapsed;
                CancelBtn.Visibility = Visibility.Collapsed;
                NextBtn.IsEnabled = false;
                break;

            case 3:
                StepSubtitle.Text = "Step 3 of 3 — Complete";
                BackBtn.Visibility = Visibility.Collapsed;
                CancelBtn.Visibility = Visibility.Collapsed;
                NextBtn.Content = "Finish";
                NextBtn.IsEnabled = true;
                break;
        }
    }

    private async Task RunInstallAsync()
    {
        ShowStep(2);

        bool enableStartup = OptStartup.IsChecked == true;
        bool desktopShortcut = OptDesktopShortcut.IsChecked == true;
        bool startMenuShortcut = OptStartMenuShortcut.IsChecked == true;
        bool launchAfter = OptLaunchAfter.IsChecked == true;

        try
        {
            UpdateProgress(12, "Stopping any running instance…", "Closing previous Live Clock processes");
            await Task.Run(StopRunningInstances);

            UpdateProgress(35, "Extracting application files…", _installedExePath);
            await Task.Run(() => ExtractEmbeddedApp(_installedExePath));

            UpdateProgress(65, "Saving preferences…", "Configuring startup setting");
            await Task.Run(() => UpdateSettingsStartupFlag(enableStartup));

            UpdateProgress(78, "Configuring Windows startup…", enableStartup ? "Enabling auto-start on sign-in" : "Skipping auto-start");
            await Task.Run(() => RegisterStartupAndUninstall(enableStartup));

            UpdateProgress(90, "Creating shortcuts…", "Adding shortcuts");
            await Task.Run(() =>
            {
                if (desktopShortcut)
                {
                    string path = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                        "Live Clock.lnk");
                    CreateShortcut(path, _installedExePath, "--settings", "Live Clock Wallpaper Settings");
                }

                if (startMenuShortcut)
                {
                    string path = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                        "Live Clock.lnk");
                    CreateShortcut(path, _installedExePath, "--settings", "Live Clock Wallpaper Settings");
                }
            });

            if (launchAfter)
            {
                UpdateProgress(96, "Launching Live Clock…", "Starting wallpaper and opening Settings");
                LaunchInstalledApp();
            }

            UpdateProgress(100, "Done", string.Empty);

            FinishMessage.Text = enableStartup
                ? "Live Clock is installed and set to start automatically every time you sign in to Windows.\n\nClick the clock icon in the system tray (under ^) or use the Desktop shortcut anytime to customize colors, format, size, and background."
                : "Live Clock is installed.\n\nYou can enable \"Start automatically with Windows\" anytime from the Settings window (click the tray icon or Desktop shortcut).";

            ShowStep(3);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Installation failed:\n\n{ex.Message}",
                "Live Clock Setup",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            ShowStep(1);
        }
    }

    private void UpdateProgress(double value, string status, string detail)
    {
        InstallProgressBar.Value = value;
        ProgressStatusText.Text = status;
        ProgressDetailText.Text = detail;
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

    private static void ExtractEmbeddedApp(string destinationPath)
    {
        string? dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        Assembly asm = Assembly.GetExecutingAssembly();
        using Stream? res = asm.GetManifestResourceStream("LiveClockApp.exe")
            ?? throw new InvalidOperationException("Embedded LiveClockApp.exe payload was not found inside the installer.");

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
        // Startup Run entry (HKCU — no admin rights needed).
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

        // Windows Settings -> Apps -> Installed apps entry.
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
