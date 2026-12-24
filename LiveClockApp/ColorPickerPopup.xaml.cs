using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LiveClockApp;

public partial class ColorPickerPanel : System.Windows.Controls.UserControl
{
    private static readonly string[] Swatches =
    [
        "#000000", "#0C0D10", "#1E222A", "#FFFFFF",
        "#FF000D", "#F43F5E", "#F59E0B", "#10B981",
        "#22D3EE", "#3B82F6", "#8B5CF6", "#E5E7EB"
    ];

    public event Action<string>? ColorChanged;
    public event Action? DoneRequested;

    private double _h; // 0..360
    private double _s; // 0..1
    private double _v; // 0..1
    private bool _draggingSv;
    private bool _draggingHue;
    private bool _suppressHexEvent;

    public ColorPickerPanel()
    {
        InitializeComponent();
        BuildSwatches();
        Loaded += (_, _) => UpdateThumbs();
    }

    public void SetHex(string hex)
    {
        System.Windows.Media.Color c = ParseColor(hex);
        RgbToHsv(c.R, c.G, c.B, out _h, out _s, out _v);
        UpdateVisuals(notify: false);
    }

    private void BuildSwatches()
    {
        PresetWrap.Children.Clear();
        foreach (string hex in Swatches)
        {
            string captured = hex;
            var btn = new System.Windows.Controls.Button
            {
                Width = 17,
                Height = 17,
                Margin = new Thickness(0, 0, 5, 5),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = hex,
                Background = new SolidColorBrush(ParseColor(hex)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(110, 128, 128, 128)),
                BorderThickness = new Thickness(1)
            };

            var template = new ControlTemplate(typeof(System.Windows.Controls.Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            template.VisualTree = border;
            btn.Template = template;

            btn.Click += (_, _) =>
            {
                System.Windows.Media.Color c = ParseColor(captured);
                RgbToHsv(c.R, c.G, c.B, out _h, out _s, out _v);
                UpdateVisuals(notify: true);
            };
            PresetWrap.Children.Add(btn);
        }
    }

    private void OnSvMouseDown(object sender, MouseButtonEventArgs e)
    {
        _draggingSv = true;
        SvArea.CaptureMouse();
        ApplySvFromPoint(e.GetPosition(SvArea));
    }

    private void OnSvMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_draggingSv) return;
        ApplySvFromPoint(e.GetPosition(SvArea));
    }

    private void OnSvMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_draggingSv) return;
        _draggingSv = false;
        SvArea.ReleaseMouseCapture();
    }

    private void ApplySvFromPoint(System.Windows.Point pt)
    {
        double w = Math.Max(1, SvArea.ActualWidth);
        double h = Math.Max(1, SvArea.ActualHeight);
        _s = Math.Clamp(pt.X / w, 0, 1);
        _v = Math.Clamp(1.0 - (pt.Y / h), 0, 1);
        UpdateVisuals(notify: true);
    }

    private void OnHueMouseDown(object sender, MouseButtonEventArgs e)
    {
        _draggingHue = true;
        HueTrack.CaptureMouse();
        ApplyHueFromPoint(e.GetPosition(HueTrack));
    }

    private void OnHueMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_draggingHue) return;
        ApplyHueFromPoint(e.GetPosition(HueTrack));
    }

    private void OnHueMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_draggingHue) return;
        _draggingHue = false;
        HueTrack.ReleaseMouseCapture();
    }

    private void ApplyHueFromPoint(System.Windows.Point pt)
    {
        double w = Math.Max(1, HueTrack.ActualWidth);
        _h = Math.Clamp(pt.X / w, 0, 1) * 359.9;
        UpdateVisuals(notify: true);
    }

    private void OnHexTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressHexEvent) return;
        string raw = HexInput.Text.Trim();
        if (raw.Length == 6 && !raw.StartsWith('#'))
        {
            raw = "#" + raw;
        }
        if (ClockSettings.NormalizeHex(raw, "") == raw.ToUpperInvariant() && raw.Length == 7)
        {
            System.Windows.Media.Color c = ParseColor(raw);
            RgbToHsv(c.R, c.G, c.B, out _h, out _s, out _v);
            UpdateVisuals(notify: true, skipHexText: true);
        }
    }

    private void OnDoneClick(object sender, RoutedEventArgs e) => DoneRequested?.Invoke();

    private void UpdateVisuals(bool notify, bool skipHexText = false)
    {
        System.Windows.Media.Color hueColor = HsvToRgb(_h, 1, 1);
        HueBaseRect.Fill = new SolidColorBrush(hueColor);

        System.Windows.Media.Color current = HsvToRgb(_h, _s, _v);
        string hex = $"#{current.R:X2}{current.G:X2}{current.B:X2}";
        LiveSwatch.Background = new SolidColorBrush(current);

        if (!skipHexText)
        {
            _suppressHexEvent = true;
            HexInput.Text = hex;
            _suppressHexEvent = false;
        }

        UpdateThumbs();

        if (notify)
        {
            ColorChanged?.Invoke(hex);
        }
    }

    private void UpdateThumbs()
    {
        double svW = SvArea.ActualWidth > 0 ? SvArea.ActualWidth : 222;
        double svH = SvArea.ActualHeight > 0 ? SvArea.ActualHeight : 140;
        Canvas.SetLeft(SvThumb, Math.Clamp(_s * svW, 0, svW) - 7);
        Canvas.SetTop(SvThumb, Math.Clamp((1 - _v) * svH, 0, svH) - 7);

        double hueW = HueTrack.ActualWidth > 0 ? HueTrack.ActualWidth : 222;
        Canvas.SetLeft(HueThumb, Math.Clamp((_h / 360.0) * hueW, 0, hueW - 6));
        Canvas.SetTop(HueThumb, 0);
    }

    private static System.Windows.Media.Color ParseColor(string hex)
    {
        try
        {
            return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return Colors.White;
        }
    }

    private static System.Windows.Media.Color HsvToRgb(double h, double s, double v)
    {
        double c = v * s;
        double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        double m = v - c;

        double r1 = 0, g1 = 0, b1 = 0;
        if (h < 60) { r1 = c; g1 = x; }
        else if (h < 120) { r1 = x; g1 = c; }
        else if (h < 180) { g1 = c; b1 = x; }
        else if (h < 240) { g1 = x; b1 = c; }
        else if (h < 300) { r1 = x; b1 = c; }
        else { r1 = c; b1 = x; }

        return System.Windows.Media.Color.FromRgb(
            (byte)Math.Round((r1 + m) * 255),
            (byte)Math.Round((g1 + m) * 255),
            (byte)Math.Round((b1 + m) * 255));
    }

    private static void RgbToHsv(byte r, byte g, byte b, out double h, out double s, out double v)
    {
        double rf = r / 255.0;
        double gf = g / 255.0;
        double bf = b / 255.0;

        double max = Math.Max(rf, Math.Max(gf, bf));
        double min = Math.Min(rf, Math.Min(gf, bf));
        double delta = max - min;

        v = max;
        s = max == 0 ? 0 : delta / max;

        if (delta == 0)
        {
            h = 0;
        }
        else if (max == rf)
        {
            h = 60 * (((gf - bf) / delta) % 6);
        }
        else if (max == gf)
        {
            h = 60 * (((bf - rf) / delta) + 2);
        }
        else
        {
            h = 60 * (((rf - gf) / delta) + 4);
        }

        if (h < 0) h += 360;
    }
}
