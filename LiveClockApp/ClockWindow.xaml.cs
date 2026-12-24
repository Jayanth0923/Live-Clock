using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace LiveClockApp;

public partial class ClockWindow : Window
{
    private sealed class DigitSlot
    {
        private readonly Grid _host;
        private readonly TextBlock _front;
        private readonly TextBlock _back;
        private readonly TranslateTransform _frontShift;
        private readonly ScaleTransform _frontScale;
        private readonly TranslateTransform _backShift;
        private readonly ScaleTransform _backScale;
        private readonly TimeSpan _duration;
        private readonly IEasingFunction _easing;

        private string? _currentChar;
        private double _travel;

        public DigitSlot(Grid host, System.Windows.Media.Brush foreground, TimeSpan duration)
        {
            _host = host;
            _duration = duration;
            _easing = new QuinticEase { EasingMode = EasingMode.EaseOut };

            (_back, _backShift, _backScale) = CreateDigitLayer(foreground);
            (_front, _frontShift, _frontScale) = CreateDigitLayer(foreground);

            _back.Opacity = 0;
            _host.Children.Add(_back);
            _host.Children.Add(_front);
        }

        private static (TextBlock Block, TranslateTransform Shift, ScaleTransform Scale) CreateDigitLayer(System.Windows.Media.Brush foreground)
        {
            var shift = new TranslateTransform(0, 0);
            var scale = new ScaleTransform(1, 1);
            var group = new TransformGroup();
            group.Children.Add(scale);
            group.Children.Add(shift);

            var tb = new TextBlock
            {
                Text = "0",
                Foreground = foreground,
                FontFamily = DisplayFont,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = group,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };
            System.Windows.Documents.Typography.SetNumeralStyle(tb, FontNumeralStyle.Lining);
            System.Windows.Documents.Typography.SetNumeralAlignment(tb, FontNumeralAlignment.Tabular);
            return (tb, shift, scale);
        }

        public void ConfigureSize(double fontSize)
        {
            double slotWidth = fontSize * 0.62;
            double slotHeight = fontSize * 1.02;
            _host.Width = slotWidth;
            _host.Height = slotHeight;
            _travel = fontSize * 0.72;

            _front.FontSize = fontSize;
            _front.LineHeight = fontSize;
            _back.FontSize = fontSize;
            _back.LineHeight = fontSize;
        }

        public void SetForeground(System.Windows.Media.Brush brush)
        {
            _front.Foreground = brush;
            _back.Foreground = brush;
        }

        public void SetFontFamily(System.Windows.Media.FontFamily fontFamily)
        {
            _front.FontFamily = fontFamily;
            _back.FontFamily = fontFamily;
        }

        public void SetDigit(char next, bool animate)
        {
            string nextStr = next.ToString();
            if (_currentChar == nextStr)
            {
                return;
            }

            string? prevStr = _currentChar;
            _currentChar = nextStr;

            // Cancel any in-flight animations before starting the next tick.
            _frontShift.BeginAnimation(TranslateTransform.YProperty, null);
            _frontScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _frontScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _front.BeginAnimation(OpacityProperty, null);

            _backShift.BeginAnimation(TranslateTransform.YProperty, null);
            _backScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _backScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _back.BeginAnimation(OpacityProperty, null);

            if (!animate || prevStr is null)
            {
                _front.Text = nextStr;
                _frontShift.Y = 0;
                _frontScale.ScaleX = 1;
                _frontScale.ScaleY = 1;
                _front.Opacity = 1;

                _back.Opacity = 0;
                _backShift.Y = 0;
                return;
            }

            // Outgoing digit rolls up and fades out.
            _back.Text = prevStr;
            _back.Opacity = 1;
            _backShift.Y = 0;
            _backScale.ScaleX = 1;
            _backScale.ScaleY = 1;

            _backShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -_travel, _duration) { EasingFunction = _easing });
            _backScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.90, _duration) { EasingFunction = _easing });
            _backScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.90, _duration) { EasingFunction = _easing });
            _back.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, _duration) { EasingFunction = _easing });

            // Incoming digit rolls up from below into center.
            _front.Text = nextStr;
            _front.Opacity = 0;
            _frontShift.Y = _travel;
            _frontScale.ScaleX = 0.90;
            _frontScale.ScaleY = 0.90;

            _frontShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(_travel, 0, _duration) { EasingFunction = _easing });
            _frontScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.90, 1, _duration) { EasingFunction = _easing });
            _frontScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.90, 1, _duration) { EasingFunction = _easing });
            _front.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, _duration) { EasingFunction = _easing });
        }
    }

    private static readonly System.Windows.Media.FontFamily DisplayFont =
        new("Bahnschrift, Segoe UI Variable Display, Segoe UI");

    private static readonly System.Windows.Media.SolidColorBrush DefaultPrimaryDigitBrush =
        CreateFrozenBrush(0xFF, 0xFF, 0xFF, 0xFF);

    private static readonly System.Windows.Media.SolidColorBrush DefaultSecondaryDigitBrush =
        CreateFrozenBrush(0xE6, 0xFF, 0xFF, 0xFF);

    private string _appliedBgImagePath = string.Empty;

    private static readonly TimeSpan HourMinRollDuration = TimeSpan.FromMilliseconds(440);
    private static readonly TimeSpan SecondRollDuration = TimeSpan.FromMilliseconds(280);
    private static readonly TimeSpan DimAnimationDuration = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan WatchdogInterval = TimeSpan.FromSeconds(2);

    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _watchdogTimer;
    private readonly uint _taskbarCreatedMsg;

    private readonly DigitSlot _slotH1;
    private readonly DigitSlot _slotH2;
    private readonly DigitSlot _slotM1;
    private readonly DigitSlot _slotM2;
    private readonly DigitSlot _slotS1;
    private readonly DigitSlot _slotS2;

    private ClockSettings _settings;
    private HwndSource? _hwndSource;
    private IntPtr _hwnd;
    private string _lastDateKey = string.Empty;
    private bool _hasRenderedOnce;
    private bool _isPaused;
    private bool _isClosingCleanly;
    private int _watchdogTickCount;

    public ClockWindow(ClockSettings settings)
    {
        InitializeComponent();

        _slotH1 = new DigitSlot(SlotH1, DefaultPrimaryDigitBrush, HourMinRollDuration);
        _slotH2 = new DigitSlot(SlotH2, DefaultPrimaryDigitBrush, HourMinRollDuration);
        _slotM1 = new DigitSlot(SlotM1, DefaultPrimaryDigitBrush, HourMinRollDuration);
        _slotM2 = new DigitSlot(SlotM2, DefaultPrimaryDigitBrush, HourMinRollDuration);
        _slotS1 = new DigitSlot(SlotS1, DefaultSecondaryDigitBrush, SecondRollDuration);
        _slotS2 = new DigitSlot(SlotS2, DefaultSecondaryDigitBrush, SecondRollDuration);

        _settings = settings;
        _taskbarCreatedMsg = NativeMethods.RegisterWindowMessage("TaskbarCreated");

        _clockTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += OnClockTick;

        _watchdogTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = WatchdogInterval
        };
        _watchdogTimer.Tick += OnWatchdogTick;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnWindowClosing;
    }

    private static System.Windows.Media.SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);

        DesktopLayerHelper.ApplyBaseWindowStyles(_hwnd);
        DesktopLayerHelper.UpdatePositionAndSize(_hwnd);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyLayoutAndTypography();
        RenderClock(DateTime.Now, animate: false);

        // Attach after WPF has finished initializing its visual tree and DPI context.
        DesktopLayerHelper.AttachBehindDesktopIcons(_hwnd);
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        DiagnosticsLog.Write($"OnLoaded: DPI={dpi.DpiScaleX:F2}x{dpi.DpiScaleY:F2} Actual={ActualWidth:F0}x{ActualHeight:F0} Mode={DesktopLayerHelper.CurrentMode}");

        EvaluatePauseState();
        _watchdogTimer.Start();
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_isClosingCleanly)
        {
            e.Cancel = true;
            return;
        }

        _clockTimer.Stop();
        _watchdogTimer.Stop();

        if (_hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource = null;
        }

        DesktopLayerHelper.Detach(_hwnd);
    }

    public void CloseCleanly()
    {
        _isClosingCleanly = true;
        Close();
    }

    public void ApplySettings(ClockSettings settings)
    {
        _settings = settings;
        ApplyLayoutAndTypography();
        RenderClock(DateTime.Now, animate: false);
        EvaluatePauseState();
    }

    public void HandleDisplaySettingsChanged()
    {
        DesktopLayerHelper.EnsureAttached(_hwnd);
        DesktopLayerHelper.UpdatePositionAndSize(_hwnd);
        ApplyLayoutAndTypography();
        RenderClock(DateTime.Now, animate: false);
    }

    public void EvaluatePauseState()
    {
        bool shouldPause = false;

        if (_settings.PauseOnBattery &&
            System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline)
        {
            shouldPause = true;
        }
        else if (_settings.PauseWhenFullscreenOrMaximized &&
                 DesktopLayerHelper.IsFullscreenOrMaximizedOnPrimary(_hwnd))
        {
            shouldPause = true;
        }

        if (shouldPause && !_isPaused)
        {
            _isPaused = true;
            _clockTimer.Stop();
        }
        else if (!shouldPause && _isPaused)
        {
            _isPaused = false;
            ScheduleNextSecondTick(animate: false);
        }
        else if (!shouldPause && !_clockTimer.IsEnabled)
        {
            ScheduleNextSecondTick(animate: false);
        }
    }

    private void OnClockTick(object? sender, EventArgs e)
    {
        if (_isPaused)
        {
            _clockTimer.Stop();
            return;
        }

        ScheduleNextSecondTick(animate: true);
    }

    private void ScheduleNextSecondTick(bool animate)
    {
        DateTime now = DateTime.Now;
        RenderClock(now, animate);

        // Schedule slightly past the next second boundary to avoid double-ticks or jitter.
        int delayMs = Math.Clamp(1000 - now.Millisecond + 8, 25, 1020);
        _clockTimer.Interval = TimeSpan.FromMilliseconds(delayMs);
        if (!_clockTimer.IsEnabled)
        {
            _clockTimer.Start();
        }
    }

    private void OnWatchdogTick(object? sender, EventArgs e)
    {
        EvaluatePauseState();

        // Keep LiveClockHost immediately behind SHELLDLL_DefView on every watchdog tick (~2s).
        _watchdogTickCount++;
        if (_watchdogTickCount >= 1)
        {
            _watchdogTickCount = 0;
            if (DesktopLayerHelper.EnsureAttached(_hwnd))
            {
                ApplyLayoutAndTypography();
            }
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }

        if (msg == NativeMethods.WM_NCHITTEST)
        {
            handled = true;
            return new IntPtr(NativeMethods.HTTRANSPARENT);
        }

        if (_taskbarCreatedMsg != 0 && (uint)msg == _taskbarCreatedMsg)
        {
            Dispatcher.BeginInvoke(() =>
            {
                DesktopLayerHelper.AttachBehindDesktopIcons(_hwnd);
                ApplyLayoutAndTypography();
            });
        }

        return IntPtr.Zero;
    }

    private void ApplyLayoutAndTypography()
    {
        // Dynamic background color / custom image
        System.Windows.Media.Color bgColor = ParseMediaColor(_settings.BackgroundHex, System.Windows.Media.Colors.Black);
        var bgBrush = new System.Windows.Media.SolidColorBrush(bgColor);
        bgBrush.Freeze();
        Background = bgBrush;
        RootGrid.Background = bgBrush;

        if (_settings.BackgroundMode == BackgroundMode.Image &&
            !string.IsNullOrWhiteSpace(_settings.BackgroundImagePath) &&
            System.IO.File.Exists(_settings.BackgroundImagePath))
        {
            if (!string.Equals(_appliedBgImagePath, _settings.BackgroundImagePath, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var bmp = new System.Windows.Media.Imaging.BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(_settings.BackgroundImagePath, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    BgImageElement.Source = bmp;
                    _appliedBgImagePath = _settings.BackgroundImagePath;
                }
                catch
                {
                    BgImageElement.Source = null;
                    _appliedBgImagePath = string.Empty;
                }
            }
            bool hasImage = BgImageElement.Source is not null;
            BgImageElement.Visibility = hasImage ? Visibility.Visible : Visibility.Collapsed;
            BgScrim.Visibility = hasImage ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            BgImageElement.Visibility = Visibility.Collapsed;
            BgScrim.Visibility = Visibility.Collapsed;
        }

        // Dynamic clock font family (defaults to Bahnschrift)
        string chosenFontName = string.IsNullOrWhiteSpace(_settings.FontFamilyName) ? "Bahnschrift" : _settings.FontFamilyName;
        var activeFont = new System.Windows.Media.FontFamily($"{chosenFontName}, Bahnschrift, Segoe UI Variable Display, Segoe UI");
        _slotH1.SetFontFamily(activeFont);
        _slotH2.SetFontFamily(activeFont);
        _slotM1.SetFontFamily(activeFont);
        _slotM2.SetFontFamily(activeFont);
        _slotS1.SetFontFamily(activeFont);
        _slotS2.SetFontFamily(activeFont);
        MeridiemText.FontFamily = activeFont;

        // Dynamic clock text color (AM/PM uses AccentBrush via XAML DynamicResource)
        System.Windows.Media.Color txtColor = ParseMediaColor(_settings.TextHex, System.Windows.Media.Colors.White);
        var primaryBrush = CreateFrozenBrush(0xFF, txtColor.R, txtColor.G, txtColor.B);
        var secondaryBrush = CreateFrozenBrush(0xE6, txtColor.R, txtColor.G, txtColor.B);
        _slotH1.SetForeground(primaryBrush);
        _slotH2.SetForeground(primaryBrush);
        _slotM1.SetForeground(primaryBrush);
        _slotM2.SetForeground(primaryBrush);
        _slotS1.SetForeground(secondaryBrush);
        _slotS2.SetForeground(secondaryBrush);

        // Date line adapts smoothly to light/dark background luminance
        double bgLum = (0.299 * bgColor.R + 0.587 * bgColor.G + 0.114 * bgColor.B) / 255.0;
        bool lightBg = _settings.BackgroundMode == BackgroundMode.Solid && bgLum > 0.55;
        DateLineText.Foreground = lightBg
            ? CreateFrozenBrush(0xFF, 0x52, 0x56, 0x5E)
            : CreateFrozenBrush(0xFF, 0x8A, 0x8E, 0x96);

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        double monW = 1920;
        double monH = 1080;
        double workLeftInset = 0;
        double workTopInset = 0;
        double workRightInset = 0;
        double workBottomInset = 0;

        if (DesktopLayerHelper.TryGetPrimaryMonitorInfo(out NativeMethods.RECT bounds, out NativeMethods.RECT work))
        {
            monW = bounds.Width / scaleX;
            monH = bounds.Height / scaleY;
            workLeftInset = Math.Max(0, (work.Left - bounds.Left) / scaleX);
            workTopInset = Math.Max(0, (work.Top - bounds.Top) / scaleY);
            workRightInset = Math.Max(0, (bounds.Right - work.Right) / scaleX);
            workBottomInset = Math.Max(0, (bounds.Bottom - work.Bottom) / scaleY);
        }

        double workW = Math.Max(320, monW - workLeftInset - workRightInset);
        double workH = Math.Max(240, monH - workTopInset - workBottomInset);

        double clockScale = _settings.ScalePercent / 100.0;
        double clampedGapScale = Math.Clamp(clockScale, 0.82, 1.18);
        double clampedDateScale = Math.Clamp(clockScale, 0.88, 1.18);

        // Match index.html hero proportions: clamp(3.2rem, min(11.5vw, 20vh), 14.5rem) * scale
        double baseFontSize = Math.Clamp(Math.Min(workW * 0.115, workH * 0.20), 51.2, 232.0);
        double fontSize = baseFontSize * clockScale;

        _slotH1.ConfigureSize(fontSize);
        _slotH2.ConfigureSize(fontSize);
        _slotM1.ConfigureSize(fontSize);
        _slotM2.ConfigureSize(fontSize);
        _slotS1.ConfigureSize(fontSize);
        _slotS2.ConfigureSize(fontSize);

        // Balanced digit pair gap matching reference image (0.06em).
        double digitGap = fontSize * 0.06;
        SlotH2.Margin = new Thickness(digitGap, 0, 0, 0);
        SlotM2.Margin = new Thickness(digitGap, 0, 0, 0);
        SlotS2.Margin = new Thickness(digitGap, 0, 0, 0);

        // Solid vivid circular ':' dots (0.145em diameter, 0.195em gap, 0.14em horizontal margin).
        // Compute vertical centering offset from the selected font's cap-height & baseline metrics.
        (double colonShiftRatio, double meridiemBottomRatio) = GetFontVerticalMetrics(chosenFontName);
        double dotSize = Math.Max(6.0, fontSize * 0.145);
        double dotGap = fontSize * 0.195;
        double colonMarginH = fontSize * 0.14;
        double colonShiftY = -fontSize * colonShiftRatio;

        ConfigureColon(ColonHM, ColonHMDotTop, ColonHMDotBottom, dotSize, dotGap, colonMarginH, colonShiftY);
        ConfigureColon(ColonMS, ColonMSDotTop, ColonMSDotBottom, dotSize, dotGap, colonMarginH, colonShiftY);

        SecondsGroup.Visibility = _settings.ShowSeconds ? Visibility.Visible : Visibility.Collapsed;

        // Baseline-aligned accent-colored AM/PM matching rendered digit baseline.
        double meridiemFont = fontSize * 0.30;
        MeridiemText.FontSize = meridiemFont;
        MeridiemText.LineHeight = meridiemFont * 0.85;
        MeridiemText.Margin = new Thickness(fontSize * 0.16, 0, 0, fontSize * meridiemBottomRatio);
        MeridiemText.Visibility = _settings.Use12Hour ? Visibility.Visible : Visibility.Collapsed;

        // Centered uppercase date line with full solid accent underline bar (~90% width).
        double dateGap = Math.Clamp(workH * 0.019, 12.0, 23.0) * clampedGapScale;
        double dateFont = Math.Clamp(Math.Min(workW * 0.015, workH * 0.027) * clampedDateScale, 13.1, 23.2);
        DateLine.Margin = new Thickness(0, dateGap, 0, 0);
        DateLine.Visibility = _settings.ShowDate ? Visibility.Visible : Visibility.Collapsed;

        DateLineText.FontSize = dateFont;
        DateUnderline.Height = Math.Clamp(dateFont * 0.17, 2.0, 3.5);
        double underlineInset = dateFont * 0.85;
        DateUnderline.Margin = new Thickness(underlineInset, Math.Max(5.0, dateFont * 0.34), underlineInset, 0);

        // Apply WorkingArea insets so the clock never slips behind the taskbar.
        double padH = Math.Clamp(workW * 0.06, 32, 96);
        double padV = Math.Clamp(workH * 0.06, 32, 72);

        switch (_settings.Position)
        {
            case ClockPosition.Right:
                double rightPad = Math.Clamp(workW * 0.11, 40, 200);
                StageGrid.Margin = new Thickness(
                    workLeftInset + padH,
                    workTopInset + padV,
                    workRightInset + rightPad,
                    workBottomInset + padV);
                ClockCard.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
                ClockCard.VerticalAlignment = System.Windows.VerticalAlignment.Center;
                DateLine.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
                break;

            case ClockPosition.BottomRight:
                double brRight = Math.Clamp(workW * 0.055, 36, 80);
                double brBottom = Math.Clamp(workH * 0.055, 34, 64);
                StageGrid.Margin = new Thickness(
                    workLeftInset + padH,
                    workTopInset + padV,
                    workRightInset + brRight,
                    workBottomInset + brBottom);
                ClockCard.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
                ClockCard.VerticalAlignment = System.Windows.VerticalAlignment.Bottom;
                DateLine.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
                break;

            case ClockPosition.Center:
            default:
                StageGrid.Margin = new Thickness(
                    workLeftInset + padH,
                    workTopInset + padV,
                    workRightInset + padH,
                    workBottomInset + padV);
                ClockCard.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
                ClockCard.VerticalAlignment = System.Windows.VerticalAlignment.Center;
                DateLine.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
                break;
        }
    }

    private static (double ColonShiftRatio, double MeridiemBottomRatio) GetFontVerticalMetrics(string fontName)
    {
        if (string.Equals(fontName, "Bahnschrift", StringComparison.OrdinalIgnoreCase))
        {
            // Pixel-measured via RenderTargetBitmap on WPF BlockLineHeight.
            return (0.1114, 0.1902);
        }

        try
        {
            var ff = new System.Windows.Media.FontFamily(fontName);
            var tf = new Typeface(ff, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            if (tf.TryGetGlyphTypeface(out GlyphTypeface? gtf) && gtf is not null && gtf.Height > 0)
            {
                double visualCenter = (gtf.Baseline - (gtf.CapsHeight / 2.0)) / gtf.Height;
                double shiftUp = Math.Clamp(0.5 - visualCenter, -0.1, 0.25);
                double baselineFromBottom = Math.Clamp((gtf.Height - gtf.Baseline) / gtf.Height, 0.05, 0.30);
                return (shiftUp, baselineFromBottom);
            }
        }
        catch { }

        return (0.06, 0.16);
    }

    private static System.Windows.Media.Color ParseMediaColor(string hex, System.Windows.Media.Color fallback)
    {
        try
        {
            return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return fallback;
        }
    }

    private static void ConfigureColon(
        StackPanel panel,
        System.Windows.Shapes.Ellipse topDot,
        System.Windows.Shapes.Ellipse bottomDot,
        double dotSize,
        double dotGap,
        double marginH,
        double shiftY)
    {
        topDot.Width = dotSize;
        topDot.Height = dotSize;
        bottomDot.Width = dotSize;
        bottomDot.Height = dotSize;
        bottomDot.Margin = new Thickness(0, dotGap, 0, 0);
        panel.Margin = new Thickness(marginH, 0, marginH, 0);
        panel.RenderTransform = new TranslateTransform(0, shiftY);
    }

    private void RenderClock(DateTime now, bool animate)
    {
        bool shouldAnimate = animate && _hasRenderedOnce;

        int hour = now.Hour;
        if (_settings.Use12Hour)
        {
            MeridiemText.Text = hour >= 12 ? "PM" : "AM";
            hour %= 12;
            if (hour == 0) hour = 12;
        }

        string hStr = hour.ToString("00", CultureInfo.InvariantCulture);
        string mStr = now.Minute.ToString("00", CultureInfo.InvariantCulture);
        string sStr = now.Second.ToString("00", CultureInfo.InvariantCulture);

        _slotH1.SetDigit(hStr[0], shouldAnimate);
        _slotH2.SetDigit(hStr[1], shouldAnimate);
        _slotM1.SetDigit(mStr[0], shouldAnimate);
        _slotM2.SetDigit(mStr[1], shouldAnimate);
        _slotS1.SetDigit(sStr[0], shouldAnimate && _settings.ShowSeconds);
        _slotS2.SetDigit(sStr[1], shouldAnimate && _settings.ShowSeconds);

        _hasRenderedOnce = true;

        if (_settings.BlinkColon)
        {
            bool isDim = (now.Second % 2) == 1;
            double colonOpacity = isDim ? 0.0 : 1.0;
            SetElementOpacity(ColonHM, colonOpacity, shouldAnimate);
            if (_settings.ShowSeconds)
            {
                SetElementOpacity(ColonMS, colonOpacity, shouldAnimate);
            }
        }
        else
        {
            SetElementOpacity(ColonHM, 1.0, animate: false);
            SetElementOpacity(ColonMS, 1.0, animate: false);
        }

        string dateKey = $"{now.Year}-{now.Month}-{now.Day}";
        if (dateKey != _lastDateKey)
        {
            _lastDateKey = dateKey;
            string dayName = now.ToString("dddd", CultureInfo.InvariantCulture).ToUpperInvariant();
            string datePart = now.ToString("d MMMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
            DateLineText.Text = $"{dayName} - {datePart}";
        }
    }

    private static void SetElementOpacity(UIElement target, double value, bool animate)
    {
        if (!animate)
        {
            target.BeginAnimation(OpacityProperty, null);
            target.Opacity = value;
            return;
        }

        var anim = new DoubleAnimation(value, DimAnimationDuration)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        target.BeginAnimation(OpacityProperty, anim);
    }
}
