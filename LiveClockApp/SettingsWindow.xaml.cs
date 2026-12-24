using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace LiveClockApp;

public partial class SettingsWindow : Window
{
    private enum ActiveColorTarget
    {
        None,
        Accent,
        Text,
        Background
    }

    private readonly Action<Action<ClockSettings>> _applyChange;
    private readonly Action _resetDefaults;
    private readonly Action _exitApp;
    private readonly Func<bool, bool> _setStartup;

    private ClockSettings _settings;
    private bool _isLoading = true;
    private bool _allowClose;
    private ActiveColorTarget _colorTarget = ActiveColorTarget.None;

    public SettingsWindow(
        ClockSettings settings,
        Action<Action<ClockSettings>> applyChange,
        Func<bool, bool> setStartup,
        Action resetDefaults,
        Action exitApp)
    {
        InitializeComponent();

        _settings = settings;
        _applyChange = applyChange;
        _setStartup = setStartup;
        _resetDefaults = resetDefaults;
        _exitApp = exitApp;

        SystemThemeHelper.ApplyToWindow(this);
        SourceInitialized += (_, _) => SystemThemeHelper.ApplyTitleBarTheme(this, SystemThemeHelper.IsSystemDarkMode());
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        ColorPicker.ColorChanged += OnLiveColorPicked;
        ColorPicker.DoneRequested += () => ColorPopup.IsOpen = false;

        PopulateSystemFonts();
        BuildAccentPresetDots();
        SyncFromSettings(settings);

        Closing += OnWindowClosing;
        Closed += (_, _) => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    public void AllowRealClose() => _allowClose = true;

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            Dispatcher.BeginInvoke(() => SystemThemeHelper.ApplyToWindow(this));
        }
    }

    public void SyncFromSettings(ClockSettings settings)
    {
        _settings = settings;
        _isLoading = true;
        try
        {
            Format12Btn.IsChecked = settings.Use12Hour;
            Format24Btn.IsChecked = !settings.Use12Hour;

            SecondsToggle.IsChecked = settings.ShowSeconds;
            BlinkColonToggle.IsChecked = settings.BlinkColon;
            DateToggle.IsChecked = settings.ShowDate;

            PosCenterBtn.IsChecked = settings.Position == ClockPosition.Center;
            PosRightBtn.IsChecked = settings.Position == ClockPosition.Right;
            PosBottomRightBtn.IsChecked = settings.Position == ClockPosition.BottomRight;

            SizeSlider.Value = settings.ScalePercent;
            SizeValueText.Text = $"{settings.ScalePercent}%";

            SelectFontInCombo(settings.FontFamilyName);

            UpdateSwatch(AccentPreviewSwatch, AccentHexText, settings.AccentHex);
            UpdateSwatch(TextPreviewSwatch, TextHexText, settings.TextHex);
            UpdateSwatch(BgPreviewSwatch, BgHexText, settings.BackgroundHex);

            BgSolidBtn.IsChecked = settings.BackgroundMode == BackgroundMode.Solid;
            BgImageBtn.IsChecked = settings.BackgroundMode == BackgroundMode.Image;
            BgColorRow.Visibility = settings.BackgroundMode == BackgroundMode.Solid ? Visibility.Visible : Visibility.Collapsed;
            BgImageRow.Visibility = settings.BackgroundMode == BackgroundMode.Image ? Visibility.Visible : Visibility.Collapsed;

            bool hasImg = !string.IsNullOrWhiteSpace(settings.BackgroundImagePath) && File.Exists(settings.BackgroundImagePath);
            ImageFileText.Text = hasImg ? Path.GetFileName(settings.BackgroundImagePath) : "No image selected";
            ClearImageBtn.Visibility = hasImg ? Visibility.Visible : Visibility.Collapsed;

            StartupToggle.IsChecked = settings.StartWithWindows;
            PauseFullscreenToggle.IsChecked = settings.PauseWhenFullscreenOrMaximized;
            PauseBatteryToggle.IsChecked = settings.PauseOnBattery;
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void PopulateSystemFonts()
    {
        FontCombo.Items.Clear();
        var fontNames = System.Windows.Media.Fonts.SystemFontFamilies
            .Select(f => f.Source)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!fontNames.Any(n => string.Equals(n, "Bahnschrift", StringComparison.OrdinalIgnoreCase)))
        {
            fontNames.Insert(0, "Bahnschrift");
        }

        foreach (string name in fontNames)
        {
            FontCombo.Items.Add(name);
        }
    }

    private void SelectFontInCombo(string fontName)
    {
        foreach (object item in FontCombo.Items)
        {
            if (item is string s && string.Equals(s, fontName, StringComparison.OrdinalIgnoreCase))
            {
                FontCombo.SelectedItem = item;
                return;
            }
        }
        SelectFontInCombo("Bahnschrift");
    }

    private void OnFontChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || _applyChange is null) return;
        if (FontCombo.SelectedItem is string fontName && !string.IsNullOrWhiteSpace(fontName))
        {
            _applyChange(s => s.FontFamilyName = fontName);
        }
    }

    private void OpenColorPopup(ActiveColorTarget target, FrameworkElement anchor, string currentHex)
    {
        _colorTarget = target;
        ColorPopup.PlacementTarget = anchor;
        ColorPicker.SetHex(currentHex);
        ColorPopup.IsOpen = true;
    }

    private void OnLiveColorPicked(string hex)
    {
        switch (_colorTarget)
        {
            case ActiveColorTarget.Accent:
                _applyChange(s => s.AccentHex = hex);
                break;
            case ActiveColorTarget.Text:
                _applyChange(s =>
                {
                    s.FollowSystemColors = false;
                    s.TextHex = hex;
                });
                break;
            case ActiveColorTarget.Background:
                _applyChange(s =>
                {
                    s.FollowSystemColors = false;
                    s.BackgroundHex = hex;
                });
                break;
        }
    }

    private void BuildAccentPresetDots()
    {
        AccentSwatches.Children.Clear();
        foreach ((string name, string hex) in ClockSettings.AccentPresets)
        {
            string capturedHex = hex;
            var btn = new System.Windows.Controls.Button
            {
                Width = 18,
                Height = 18,
                Margin = new Thickness(0, 0, 4, 0),
                Padding = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"{name} ({hex})",
                Background = ParseBrush(hex),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 128, 128, 128)),
                BorderThickness = new Thickness(1)
            };

            var template = new ControlTemplate(typeof(System.Windows.Controls.Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            borderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.Click += (_, _) => _applyChange(s => s.AccentHex = capturedHex);
            AccentSwatches.Children.Add(btn);
        }
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        ColorPopup.IsOpen = false;
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void OnFormatChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _applyChange is null) return;
        bool use12h = Format12Btn.IsChecked == true;
        _applyChange(s => s.Use12Hour = use12h);
    }

    private void OnPositionChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _applyChange is null) return;
        ClockPosition pos = PosRightBtn.IsChecked == true
            ? ClockPosition.Right
            : PosBottomRightBtn.IsChecked == true
                ? ClockPosition.BottomRight
                : ClockPosition.Center;
        _applyChange(s => s.Position = pos);
    }

    private void OnBgModeChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _applyChange is null) return;
        BackgroundMode mode = BgImageBtn.IsChecked == true ? BackgroundMode.Image : BackgroundMode.Solid;
        _applyChange(s => s.BackgroundMode = mode);
    }

    private void OnControlChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _applyChange is null) return;
        bool showSec = SecondsToggle.IsChecked == true;
        bool blinkColon = BlinkColonToggle.IsChecked == true;
        bool showDate = DateToggle.IsChecked == true;
        bool pauseFs = PauseFullscreenToggle.IsChecked == true;
        bool pauseBat = PauseBatteryToggle.IsChecked == true;

        _applyChange(s =>
        {
            s.ShowSeconds = showSec;
            s.BlinkColon = blinkColon;
            s.ShowDate = showDate;
            s.PauseWhenFullscreenOrMaximized = pauseFs;
            s.PauseOnBattery = pauseBat;
        });
    }

    private void OnCreditLinkNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
        }
        catch { }
        e.Handled = true;
    }

    private void OnSizeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isLoading || _applyChange is null || SizeValueText is null) return;
        int pct = (int)Math.Round(e.NewValue);
        SizeValueText.Text = $"{pct}%";
        _applyChange(s => s.ScalePercent = pct);
    }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _setStartup is null) return;
        bool desired = StartupToggle.IsChecked == true;
        if (!_setStartup(desired))
        {
            _isLoading = true;
            StartupToggle.IsChecked = !desired;
            _isLoading = false;
        }
    }

    private void OnPickAccentColor(object sender, RoutedEventArgs e) =>
        OpenColorPopup(ActiveColorTarget.Accent, AccentPickerBtn, _settings.AccentHex);

    private void OnPickTextColor(object sender, RoutedEventArgs e) =>
        OpenColorPopup(ActiveColorTarget.Text, TextPickerBtn, _settings.TextHex);

    private void OnPickBackgroundColor(object sender, RoutedEventArgs e) =>
        OpenColorPopup(ActiveColorTarget.Background, BgPickerBtn, _settings.BackgroundHex);

    private void OnChooseImage(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.OpenFileDialog
        {
            Title = "Choose background image",
            Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            string selected = dialog.FileName;
            _applyChange(s =>
            {
                s.BackgroundMode = BackgroundMode.Image;
                s.BackgroundImagePath = selected;
            });
        }
    }

    private void OnClearImage(object sender, RoutedEventArgs e)
    {
        _applyChange(s =>
        {
            s.BackgroundImagePath = string.Empty;
            s.BackgroundMode = BackgroundMode.Solid;
        });
    }

    private void OnResetDefaults(object sender, RoutedEventArgs e) => _resetDefaults();

    private void OnExitWallpaper(object sender, RoutedEventArgs e) => _exitApp();

    private void OnDoneClick(object sender, RoutedEventArgs e)
    {
        ColorPopup.IsOpen = false;
        Hide();
    }

    private static void UpdateSwatch(Border swatch, TextBlock hexText, string hex)
    {
        swatch.Background = ParseBrush(hex);
        hexText.Text = hex.ToUpperInvariant();
    }

    private static SolidColorBrush ParseBrush(string hex)
    {
        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            return new SolidColorBrush(color);
        }
        catch
        {
            return new SolidColorBrush(Colors.White);
        }
    }
}
