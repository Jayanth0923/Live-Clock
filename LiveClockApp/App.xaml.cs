using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace LiveClockApp;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\LiveClockWallpaper_SingleInstance_Mutex";
    private const string ShowSettingsEventName = @"Local\LiveClockWallpaper_ShowSettings_Event";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showSettingsEvent;
    private RegisteredWaitHandle? _showSettingsWaitHandle;

    private ClockSettings _settings = new();
    private ClockWindow? _clockWindow;
    private SettingsWindow? _settingsWindow;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private System.Windows.Forms.ContextMenuStrip? _trayMenu;
    private Icon? _generatedIcon;
    private readonly List<Bitmap> _swatchBitmaps = [];

    private System.Windows.Forms.ToolStripMenuItem? _item12h;
    private System.Windows.Forms.ToolStripMenuItem? _itemSeconds;
    private System.Windows.Forms.ToolStripMenuItem? _itemDate;
    private readonly Dictionary<ClockPosition, System.Windows.Forms.ToolStripMenuItem> _posItems = [];
    private readonly Dictionary<int, System.Windows.Forms.ToolStripMenuItem> _scaleItems = [];
    private readonly Dictionary<string, System.Windows.Forms.ToolStripMenuItem> _accentItems = new(StringComparer.OrdinalIgnoreCase);
    private System.Windows.Forms.ToolStripMenuItem? _itemPauseFullscreen;
    private System.Windows.Forms.ToolStripMenuItem? _itemPauseBattery;
    private System.Windows.Forms.ToolStripMenuItem? _itemStartup;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool isUninstall = e.Args.Any(a => string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase));
        bool isStartupLaunch = e.Args.Any(a =>
            string.Equals(a, "--startup", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase));

        if (isUninstall)
        {
            StopOtherInstances();
            StartupManager.PerformUninstall();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            DiagnosticsLog.Write($"DispatcherUnhandledException: {args.Exception}");
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            DiagnosticsLog.Write($"UnhandledException: {args.ExceptionObject}");
        };

        _singleInstanceMutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // Signal the already-running instance to open the Settings Window instead of failing silently.
            if (!isStartupLaunch)
            {
                try
                {
                    using var existingEvent = EventWaitHandle.OpenExisting(ShowSettingsEventName);
                    existingEvent.Set();
                }
                catch { }
            }

            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            Shutdown();
            return;
        }

        DiagnosticsLog.Reset();

        _showSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName);
        _showSettingsWaitHandle = ThreadPool.RegisterWaitForSingleObject(
            _showSettingsEvent,
            (_, _) => Dispatcher.BeginInvoke(ShowSettingsWindow),
            state: null,
            millisecondsTimeOutInterval: Timeout.Infinite,
            executeOnlyOnce: false);

        _settings = SettingsStore.Load();
        StartupManager.EnsureSynced(_settings.StartWithWindows);
        SettingsStore.Save(_settings);

        ApplyAccentResources(_settings.AccentHex);

        _clockWindow = new ClockWindow(_settings);
        _clockWindow.Show();

        CreateTrayIcon();
        SyncMenuChecks();

        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        if (e.Args.Any(a => string.Equals(a, "--settings", StringComparison.OrdinalIgnoreCase)))
        {
            ShowSettingsWindow();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

        _showSettingsWaitHandle?.Unregister(null);
        _showSettingsWaitHandle = null;
        _showSettingsEvent?.Dispose();
        _showSettingsEvent = null;

        if (_settingsWindow is not null)
        {
            _settingsWindow.AllowRealClose();
            _settingsWindow.Close();
            _settingsWindow = null;
        }

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _trayMenu?.Dispose();
        _trayMenu = null;

        foreach (Bitmap bmp in _swatchBitmaps)
        {
            bmp.Dispose();
        }
        _swatchBitmaps.Clear();

        _generatedIcon?.Dispose();
        _generatedIcon = null;

        if (_clockWindow is not null)
        {
            _clockWindow.CloseCleanly();
            _clockWindow = null;
        }

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Ignore if released from a different context.
            }
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        base.OnExit(e);
    }

    private static void StopOtherInstances()
    {
        int currentPid = Environment.ProcessId;
        foreach (var proc in System.Diagnostics.Process.GetProcessesByName("LiveClockApp"))
        {
            if (proc.Id == currentPid) continue;
            try
            {
                proc.Kill();
                proc.WaitForExit(2000);
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }
    }

    private void ShowSettingsWindow()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(
                _settings,
                applyChange: mutate => UpdateAndSave(() => mutate(_settings)),
                setStartup: SetStartupPreference,
                resetDefaults: ResetSettingsToDefault,
                exitApp: Shutdown);
        }
        else
        {
            _settingsWindow.SyncFromSettings(_settings);
        }

        if (!_settingsWindow.IsVisible)
        {
            _settingsWindow.Show();
        }

        if (_settingsWindow.WindowState == WindowState.Minimized)
        {
            _settingsWindow.WindowState = WindowState.Normal;
        }

        _settingsWindow.Activate();
        _settingsWindow.Topmost = true;
        _settingsWindow.Topmost = false;
        _settingsWindow.Focus();
    }

    private bool SetStartupPreference(bool enabled)
    {
        if (!StartupManager.SetEnabled(enabled))
        {
            return false;
        }

        _settings.StartWithWindows = enabled;
        SettingsStore.Save(_settings);
        SyncMenuChecks();
        _settingsWindow?.SyncFromSettings(_settings);
        return true;
    }

    private void ResetSettingsToDefault()
    {
        bool keepStartup = _settings.StartWithWindows;
        _settings = ClockSettings.CreateDefault();
        _settings.StartWithWindows = keepStartup;
        ApplyAccentResources(_settings.AccentHex);
        _clockWindow?.ApplySettings(_settings);
        SettingsStore.Save(_settings);
        SyncMenuChecks();
        RefreshTrayIcon();
        _settingsWindow?.SyncFromSettings(_settings);
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_settings.FollowSystemColors)
                {
                    _settings.ApplySystemBaseColors(SystemThemeHelper.IsSystemDarkMode());
                    _clockWindow?.ApplySettings(_settings);
                    SettingsStore.Save(_settings);
                    _settingsWindow?.SyncFromSettings(_settings);
                }
            });
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() => _clockWindow?.HandleDisplaySettingsChanged());
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(() => _clockWindow?.EvaluatePauseState());
    }

    private void ApplyAccentResources(string hex)
    {
        System.Windows.Media.Color color;
        try
        {
            color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            color = System.Windows.Media.Color.FromRgb(0xFF, 0x00, 0x0D);
        }

        Resources["AccentColor"] = color;
        Resources["AccentBrush"] = new System.Windows.Media.SolidColorBrush(color);
    }

    private void UpdateAndSave(Action mutate)
    {
        mutate();
        _settings.Normalize();
        ApplyAccentResources(_settings.AccentHex);
        _clockWindow?.ApplySettings(_settings);
        SettingsStore.Save(_settings);
        SyncMenuChecks();
        RefreshTrayIcon();
        _settingsWindow?.SyncFromSettings(_settings);
    }

    private void CreateTrayIcon()
    {
        _trayMenu = new System.Windows.Forms.ContextMenuStrip();

        var itemOpenSettings = new System.Windows.Forms.ToolStripMenuItem("Open Settings…")
        {
            Font = new Font(_trayMenu.Font, System.Drawing.FontStyle.Bold)
        };
        itemOpenSettings.Click += (_, _) => ShowSettingsWindow();

        _item12h = new System.Windows.Forms.ToolStripMenuItem("12-Hour Format")
        {
            CheckOnClick = false
        };
        _item12h.Click += (_, _) => UpdateAndSave(() => _settings.Use12Hour = !_settings.Use12Hour);

        _itemSeconds = new System.Windows.Forms.ToolStripMenuItem("Show Seconds")
        {
            CheckOnClick = false
        };
        _itemSeconds.Click += (_, _) => UpdateAndSave(() => _settings.ShowSeconds = !_settings.ShowSeconds);

        _itemDate = new System.Windows.Forms.ToolStripMenuItem("Show Date")
        {
            CheckOnClick = false
        };
        _itemDate.Click += (_, _) => UpdateAndSave(() => _settings.ShowDate = !_settings.ShowDate);

        // Position submenu
        var positionMenu = new System.Windows.Forms.ToolStripMenuItem("Position");
        foreach ((ClockPosition pos, string label) in new[]
        {
            (ClockPosition.Center, "Center"),
            (ClockPosition.Right, "Right"),
            (ClockPosition.BottomRight, "Bottom-Right")
        })
        {
            var item = new System.Windows.Forms.ToolStripMenuItem(label);
            ClockPosition captured = pos;
            item.Click += (_, _) => UpdateAndSave(() => _settings.Position = captured);
            _posItems[pos] = item;
            positionMenu.DropDownItems.Add(item);
        }

        // Size submenu
        var sizeMenu = new System.Windows.Forms.ToolStripMenuItem("Size");
        foreach (int scale in ClockSettings.AllowedScales)
        {
            var item = new System.Windows.Forms.ToolStripMenuItem($"{scale}%");
            int captured = scale;
            item.Click += (_, _) => UpdateAndSave(() => _settings.ScalePercent = captured);
            _scaleItems[scale] = item;
            sizeMenu.DropDownItems.Add(item);
        }

        // Accent Color submenu
        var accentMenu = new System.Windows.Forms.ToolStripMenuItem("Accent Color");
        foreach ((string name, string hex) in ClockSettings.AccentPresets)
        {
            Bitmap swatch = CreateColorSwatch(hex);
            _swatchBitmaps.Add(swatch);
            var item = new System.Windows.Forms.ToolStripMenuItem($"{name}  ({hex})", swatch);
            string capturedHex = hex;
            item.Click += (_, _) => UpdateAndSave(() => _settings.AccentHex = capturedHex);
            _accentItems[hex] = item;
            accentMenu.DropDownItems.Add(item);
        }

        _itemPauseFullscreen = new System.Windows.Forms.ToolStripMenuItem("Pause when fullscreen/maximized");
        _itemPauseFullscreen.Click += (_, _) =>
            UpdateAndSave(() => _settings.PauseWhenFullscreenOrMaximized = !_settings.PauseWhenFullscreenOrMaximized);

        _itemPauseBattery = new System.Windows.Forms.ToolStripMenuItem("Pause on battery");
        _itemPauseBattery.Click += (_, _) =>
            UpdateAndSave(() => _settings.PauseOnBattery = !_settings.PauseOnBattery);

        _itemStartup = new System.Windows.Forms.ToolStripMenuItem("Start with Windows");
        _itemStartup.Click += (_, _) => SetStartupPreference(!_settings.StartWithWindows);

        var itemExit = new System.Windows.Forms.ToolStripMenuItem("Exit");
        itemExit.Click += (_, _) => Shutdown();

        _trayMenu.Items.AddRange(
        [
            itemOpenSettings,
            new System.Windows.Forms.ToolStripSeparator(),
            _item12h,
            _itemSeconds,
            _itemDate,
            new System.Windows.Forms.ToolStripSeparator(),
            positionMenu,
            sizeMenu,
            accentMenu,
            new System.Windows.Forms.ToolStripSeparator(),
            _itemPauseFullscreen,
            _itemPauseBattery,
            _itemStartup,
            new System.Windows.Forms.ToolStripSeparator(),
            itemExit
        ]);

        _generatedIcon = LoadAppTrayIcon() ?? CreateTrayIconGraphic(_settings.AccentHex);
        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = _generatedIcon,
            Text = "Live Clock Wallpaper (Click for Settings)",
            ContextMenuStrip = _trayMenu,
            Visible = true
        };

        _trayIcon.MouseClick += (_, args) =>
        {
            if (args.Button == System.Windows.Forms.MouseButtons.Left)
            {
                Dispatcher.BeginInvoke(ShowSettingsWindow);
            }
        };
    }

    private void SyncMenuChecks()
    {
        if (_item12h is not null)
        {
            _item12h.Checked = _settings.Use12Hour;
            _item12h.ShortcutKeyDisplayString = _settings.Use12Hour ? "12h" : "24h";
        }
        if (_itemSeconds is not null) _itemSeconds.Checked = _settings.ShowSeconds;
        if (_itemDate is not null) _itemDate.Checked = _settings.ShowDate;

        foreach ((ClockPosition pos, System.Windows.Forms.ToolStripMenuItem item) in _posItems)
        {
            item.Checked = _settings.Position == pos;
        }

        foreach ((int scale, System.Windows.Forms.ToolStripMenuItem item) in _scaleItems)
        {
            item.Checked = _settings.ScalePercent == scale;
        }

        foreach ((string hex, System.Windows.Forms.ToolStripMenuItem item) in _accentItems)
        {
            item.Checked = string.Equals(_settings.AccentHex, hex, StringComparison.OrdinalIgnoreCase);
        }

        if (_itemPauseFullscreen is not null) _itemPauseFullscreen.Checked = _settings.PauseWhenFullscreenOrMaximized;
        if (_itemPauseBattery is not null) _itemPauseBattery.Checked = _settings.PauseOnBattery;
        if (_itemStartup is not null) _itemStartup.Checked = _settings.StartWithWindows;
    }

    private void RefreshTrayIcon()
    {
        // Keep the crisp branded app icon in the tray.
    }

    private static Icon? LoadAppTrayIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/app-icon.ico"));
            if (streamInfo?.Stream is not null)
            {
                using var s = streamInfo.Stream;
                return new Icon(s, new System.Drawing.Size(32, 32));
            }
        }
        catch { }
        return null;
    }

    private static Bitmap CreateColorSwatch(string hex)
    {
        var bmp = new Bitmap(14, 14);
        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(System.Drawing.Color.Transparent);
        System.Drawing.Color c = ColorTranslator.FromHtml(hex);
        using var fill = new SolidBrush(c);
        using var border = new Pen(System.Drawing.Color.FromArgb(90, 255, 255, 255), 1f);
        g.FillEllipse(fill, 2, 2, 10, 10);
        g.DrawEllipse(border, 2, 2, 10, 10);
        return bmp;
    }

    private static Icon CreateTrayIconGraphic(string accentHex)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(System.Drawing.Color.Transparent);

        using (GraphicsPath path = CreateRoundedRect(new RectangleF(1.5f, 1.5f, size - 3f, size - 3f), 7f))
        using (var bg = new SolidBrush(System.Drawing.Color.FromArgb(255, 8, 9, 10)))
        using (var border = new Pen(System.Drawing.Color.FromArgb(255, 58, 62, 70), 1.5f))
        {
            g.FillPath(bg, path);
            g.DrawPath(border, path);
        }

        using (var whitePen = new Pen(System.Drawing.Color.FromArgb(255, 242, 244, 247), 2.5f))
        {
            whitePen.StartCap = LineCap.Round;
            whitePen.EndCap = LineCap.Round;
            g.DrawLine(whitePen, 9f, 11f, 9f, 21f);
            g.DrawLine(whitePen, 23f, 11f, 23f, 21f);
        }

        System.Drawing.Color accent = ColorTranslator.FromHtml(accentHex);
        using (var accentBrush = new SolidBrush(accent))
        {
            g.FillEllipse(accentBrush, 14f, 10.5f, 4f, 4f);
            g.FillEllipse(accentBrush, 14f, 17.5f, 4f, 4f);
        }

        IntPtr hIcon = bmp.GetHicon();
        using var tempIcon = Icon.FromHandle(hIcon);
        var cloned = (Icon)tempIcon.Clone();
        DestroyIcon(hIcon);
        return cloned;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        float d = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
