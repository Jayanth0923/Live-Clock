using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LiveClockApp;

public partial class SettingsWindow : Window
{
    private readonly Action<Action<ClockSettings>> _applyChange;
    private readonly Action _resetDefaults;
    private readonly Action _exitApp;
    private readonly Func<bool, bool> _setStartup;

    private ClockSettings _settings;
    private bool _isLoading;
    private bool _allowClose;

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

        BuildAccentPresetDots();
        SyncFromSettings(settings);

        Closing += OnWindowClosing;
    }

    public void AllowRealClose() => _allowClose = true;

    public void SyncFromSettings(ClockSettings settings)
    {
        _settings = settings;
        _isLoading = true;
        try
        {
            Format12Btn.IsChecked = settings.Use12Hour;
            Format24Btn.IsChecked = !settings.Use12Hour;

            SecondsToggle.IsChecked = settings.ShowSeconds;
            DateToggle.IsChecked = settings.ShowDate;

            PosCenterBtn.IsChecked = settings.Position == ClockPosition.Center;
            PosRightBtn.IsChecked = settings.Position == ClockPosition.Right;
            PosBottomRightBtn.IsChecked = settings.Position == ClockPosition.BottomRight;

            SizeSlider.Value = settings.ScalePercent;
            SizeValueText.Text = $"{settings.ScalePercent}%";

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

    private void BuildAccentPresetDots()
    {
        AccentSwatches.Children.Clear();
        foreach ((string name, string hex) in ClockSettings.AccentPresets)
        {
            string capturedHex = hex;
            var btn = new System.Windows.Controls.Button
            {
                Width = 20,
                Height = 20,
                Margin = new Thickness(0, 0, 5, 0),
                Padding = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"{name} ({hex})",
                Background = ParseBrush(hex),
                BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };

            var template = new ControlTemplate(typeof(System.Windows.Controls.Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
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
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void OnFormatChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        bool use12h = Format12Btn.IsChecked == true;
        _applyChange(s => s.Use12Hour = use12h);
    }

    private void OnPositionChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        ClockPosition pos = PosRightBtn.IsChecked == true
            ? ClockPosition.Right
            : PosBottomRightBtn.IsChecked == true
                ? ClockPosition.BottomRight
                : ClockPosition.Center;
        _applyChange(s => s.Position = pos);
    }

    private void OnBgModeChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        BackgroundMode mode = BgImageBtn.IsChecked == true ? BackgroundMode.Image : BackgroundMode.Solid;
        _applyChange(s => s.BackgroundMode = mode);
    }

    private void OnControlChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        bool showSec = SecondsToggle.IsChecked == true;
        bool showDate = DateToggle.IsChecked == true;
        bool pauseFs = PauseFullscreenToggle.IsChecked == true;
        bool pauseBat = PauseBatteryToggle.IsChecked == true;

        _applyChange(s =>
        {
            s.ShowSeconds = showSec;
            s.ShowDate = showDate;
            s.PauseWhenFullscreenOrMaximized = pauseFs;
            s.PauseOnBattery = pauseBat;
        });
    }

    private void OnSizeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isLoading || SizeValueText is null) return;
        int pct = (int)Math.Round(e.NewValue);
        SizeValueText.Text = $"{pct}%";
        _applyChange(s => s.ScalePercent = pct);
    }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        bool desired = StartupToggle.IsChecked == true;
        if (!_setStartup(desired))
        {
            _isLoading = true;
            StartupToggle.IsChecked = !desired;
            _isLoading = false;
        }
    }

    private void OnPickAccentColor(object sender, RoutedEventArgs e)
    {
        string? hex = ShowColorDialog(_settings.AccentHex);
        if (hex is not null)
        {
            _applyChange(s => s.AccentHex = hex);
        }
    }

    private void OnPickTextColor(object sender, RoutedEventArgs e)
    {
        string? hex = ShowColorDialog(_settings.TextHex);
        if (hex is not null)
        {
            _applyChange(s => s.TextHex = hex);
        }
    }

    private void OnPickBackgroundColor(object sender, RoutedEventArgs e)
    {
        string? hex = ShowColorDialog(_settings.BackgroundHex);
        if (hex is not null)
        {
            _applyChange(s => s.BackgroundHex = hex);
        }
    }

    private void OnChooseImage(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.OpenFileDialog
        {
            Title = "Choose Background Image",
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

    private void OnDoneClick(object sender, RoutedEventArgs e) => Hide();

    private static string? ShowColorDialog(string currentHex)
    {
        using var dialog = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = System.Drawing.ColorTranslator.FromHtml(currentHex)
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            System.Drawing.Color c = dialog.Color;
            return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        }

        return null;
    }

    private static void UpdateSwatch(Border swatch, TextBlock hexText, string hex)
    {
        swatch.Background = ParseBrush(hex);
        hexText.Text = hex.ToUpperInvariant();
    }

    private static System.Windows.Media.SolidColorBrush ParseBrush(string hex)
    {
        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            return new System.Windows.Media.SolidColorBrush(color);
        }
        catch
        {
            return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White);
        }
    }
}
