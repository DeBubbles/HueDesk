using System.Windows;
using System.Windows.Media;

namespace HueDesk.Controls;

/// <summary>
/// Tekent een lijnicoon uit een pad op een raster van 24x24 (zie Hue/Icons.cs),
/// geschaald naar de grootte van het element, met afgeronde lijnen.
/// </summary>
public class LineIcon : FrameworkElement
{
    private static readonly Dictionary<string, Geometry> Cache = new();

    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(string), typeof(LineIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(LineIcon),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(LineIcon),
        new FrameworkPropertyMetadata(1.7, FrameworkPropertyMetadataOptions.AffectsRender));

    public string? Data { get => (string?)GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    /// <summary>Lijndikte in eenheden van het 24x24-raster.</summary>
    public double StrokeThickness { get => (double)GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        Geometry? geometry = GetGeometry(Data);
        double size = Math.Min(ActualWidth, ActualHeight);
        if (geometry == null || size <= 0) return;

        double scale = size / 24.0;
        dc.PushTransform(new TranslateTransform((ActualWidth - size) / 2, (ActualHeight - size) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        var pen = new Pen(Stroke, StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        dc.DrawGeometry(null, pen, geometry);
        dc.Pop();
        dc.Pop();
    }

    private static Geometry? GetGeometry(string? data)
    {
        if (string.IsNullOrWhiteSpace(data)) return null;
        if (Cache.TryGetValue(data, out Geometry? cached)) return cached;
        try
        {
            Geometry g = Geometry.Parse(data);
            g.Freeze();
            Cache[data] = g;
            return g;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
