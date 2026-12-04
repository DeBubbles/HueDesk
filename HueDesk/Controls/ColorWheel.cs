using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using HueDesk.Hue;

namespace HueDesk.Controls;

/// <summary>
/// Basis voor de pickers: klikken en slepen voert het Command uit met de gekozen waarde.
/// Het viewmodel zorgt zelf voor throttling richting de bridge.
/// </summary>
public abstract class PickerBase : Grid
{
    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(PickerBase));

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    private bool _dragging;

    protected PickerBase()
    {
        Background = Brushes.Transparent;
        Cursor = Cursors.Hand;
        IsEnabledChanged += (s, e) => Opacity = IsEnabled ? 1.0 : 0.35;
    }

    protected abstract object? ValueFromPoint(Point p);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _dragging = true;
        CaptureMouse();
        Pick(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) Pick(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();
        Pick(e.GetPosition(this));
    }

    private void Pick(Point p)
    {
        object? value = ValueFromPoint(p);
        if (value != null && Command?.CanExecute(value) == true) Command.Execute(value);
    }
}

/// <summary>Rond kleurwiel zoals in de Hue-app. Hoek = kleurtint, afstand tot het midden = verzadiging.</summary>
public class ColorWheel : PickerBase
{
    public static readonly DependencyProperty SelectedColorProperty =
        DependencyProperty.Register(nameof(SelectedColor), typeof(Color), typeof(ColorWheel),
            new PropertyMetadata(Colors.White, (d, e) => ((ColorWheel)d).UpdateMarker()));

    /// <summary>Kleur waar de marker staat (enkel lezen vanuit het viewmodel).</summary>
    public Color SelectedColor
    {
        get => (Color)GetValue(SelectedColorProperty);
        set => SetValue(SelectedColorProperty, value);
    }

    private readonly Canvas _canvas = new() { IsHitTestVisible = false };
    private readonly Ellipse _marker = new()
    {
        Width = 26,
        Height = 26,
        Stroke = Brushes.White,
        StrokeThickness = 3,
        Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = 0.7 }
    };

    public ColorWheel()
    {
        var image = new Image { Source = CreateWheelBitmap(360), Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        Children.Add(image);
        _canvas.Children.Add(_marker);
        Children.Add(_canvas);
        SizeChanged += (s, e) => UpdateMarker();
    }

    private double Radius => Math.Min(ActualWidth, ActualHeight) / 2.0;
    private Point Center => new(ActualWidth / 2.0, ActualHeight / 2.0);

    protected override object? ValueFromPoint(Point p)
    {
        double r = Radius;
        if (r <= 0) return null;
        double dx = p.X - Center.X, dy = p.Y - Center.Y;
        double dist = Math.Min(Math.Sqrt(dx * dx + dy * dy), r);
        double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
        if (angle < 0) angle += 360;

        ColorMath.Rgb rgb = ColorMath.HsvToRgb(angle, dist / r, 1.0);
        Color color = Color.FromRgb(rgb.R, rgb.G, rgb.B);
        SetCurrentValue(SelectedColorProperty, color); // marker meteen verplaatsen
        return color;
    }

    private void UpdateMarker()
    {
        double r = Radius;
        if (r <= 0) return;
        Color c = SelectedColor;
        (double h, double s, _) = ColorMath.RgbToHsv(new ColorMath.Rgb(c.R, c.G, c.B));
        double a = h * Math.PI / 180.0;
        double dist = s * r;
        _marker.Fill = new SolidColorBrush(c);
        Canvas.SetLeft(_marker, Center.X + Math.Cos(a) * dist - _marker.Width / 2);
        Canvas.SetTop(_marker, Center.Y + Math.Sin(a) * dist - _marker.Height / 2);
    }

    private static BitmapSource CreateWheelBitmap(int size)
    {
        double r = size / 2.0;
        byte[] px = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                double dx = x + 0.5 - r, dy = y + 0.5 - r;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                if (dist > r) continue;
                double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                if (angle < 0) angle += 360;
                ColorMath.Rgb c = ColorMath.HsvToRgb(angle, dist / r, 1.0);
                int i = (y * size + x) * 4;
                double alpha = Math.Min(1.0, r - dist); // gladde rand
                px[i] = c.B; px[i + 1] = c.G; px[i + 2] = c.R; px[i + 3] = (byte)(255 * alpha);
            }
        }
        BitmapSource bmp = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, px, size * 4);
        bmp.Freeze();
        return bmp;
    }
}

/// <summary>Strook voor wit licht: links warm, rechts koel (zoals de wit-tab in de Hue-app).</summary>
public class WhiteBar : PickerBase
{
    public static readonly DependencyProperty MirekProperty =
        DependencyProperty.Register(nameof(Mirek), typeof(int), typeof(WhiteBar),
            new PropertyMetadata(366, (d, e) => ((WhiteBar)d).UpdateMarker()));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(int), typeof(WhiteBar),
            new PropertyMetadata(153, (d, e) => ((WhiteBar)d).Rebuild()));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(int), typeof(WhiteBar),
            new PropertyMetadata(500, (d, e) => ((WhiteBar)d).Rebuild()));

    public int Mirek { get => (int)GetValue(MirekProperty); set => SetValue(MirekProperty, value); }
    public int Minimum { get => (int)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public int Maximum { get => (int)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    private readonly Border _bar = new() { CornerRadius = new CornerRadius(14) };
    private readonly Canvas _canvas = new() { IsHitTestVisible = false };
    private readonly Ellipse _marker = new()
    {
        Stroke = Brushes.White,
        StrokeThickness = 3,
        Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = 0.7 }
    };

    public WhiteBar()
    {
        Children.Add(_bar);
        _canvas.Children.Add(_marker);
        Children.Add(_canvas);
        SizeChanged += (s, e) => UpdateMarker();
        Rebuild();
    }

    private void Rebuild()
    {
        // Verloop van warm (maximum mirek) naar koel (minimum mirek), met de echte kleuren van die temperaturen.
        var stops = new GradientStopCollection();
        for (int i = 0; i <= 6; i++)
        {
            double t = i / 6.0;
            ColorMath.Rgb c = ColorMath.MirekToRgb((int)(Maximum - t * (Maximum - Minimum)));
            stops.Add(new GradientStop(Color.FromRgb(c.R, c.G, c.B), t));
        }
        _bar.Background = new LinearGradientBrush(stops, 0);
        UpdateMarker();
    }

    protected override object? ValueFromPoint(Point p)
    {
        if (ActualWidth <= 0) return null;
        double t = Math.Max(0, Math.Min(1, p.X / ActualWidth));
        int mirek = (int)Math.Round(Maximum - t * (Maximum - Minimum));
        SetCurrentValue(MirekProperty, mirek);
        return mirek;
    }

    private void UpdateMarker()
    {
        if (ActualWidth <= 0 || Maximum <= Minimum) return;
        int m = Math.Max(Minimum, Math.Min(Maximum, Mirek));
        double t = (Maximum - m) / (double)(Maximum - Minimum);
        double size = ActualHeight + 4;
        _marker.Width = size;
        _marker.Height = size;
        ColorMath.Rgb c = ColorMath.MirekToRgb(m);
        _marker.Fill = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        Canvas.SetLeft(_marker, t * (ActualWidth - size));
        Canvas.SetTop(_marker, -2);
    }
}
