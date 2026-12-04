namespace HueDesk.Hue;

/// <summary>
/// Kleurconversies tussen RGB, HSV, CIE xy (wat de Hue API gebruikt) en mirek (wit).
/// Gebaseerd op de formules uit de Philips Hue-documentatie (sRGB, D65).
/// </summary>
public static class ColorMath
{
    public readonly record struct Rgb(byte R, byte G, byte B);

    public static XY RgbToXy(Rgb c)
    {
        double r = Linear(c.R / 255.0);
        double g = Linear(c.G / 255.0);
        double b = Linear(c.B / 255.0);

        double X = r * 0.4124 + g * 0.3576 + b * 0.1805;
        double Y = r * 0.2126 + g * 0.7152 + b * 0.0722;
        double Z = r * 0.0193 + g * 0.1192 + b * 0.9505;
        double sum = X + Y + Z;
        if (sum <= 0) return new XY { X = 0.3127, Y = 0.3290 }; // wit punt
        return new XY { X = X / sum, Y = Y / sum };
    }

    /// <summary>xy naar een (volle helderheid) RGB-kleur, voor weergave in de UI.</summary>
    public static Rgb XyToRgb(XY xy)
    {
        double x = xy.X, y = Math.Max(xy.Y, 0.0001);
        double Y = 1.0;
        double X = Y / y * x;
        double Z = Y / y * (1 - x - y);

        double r = X * 3.2406 - Y * 1.5372 - Z * 0.4986;
        double g = -X * 0.9689 + Y * 1.8758 + Z * 0.0415;
        double b = X * 0.0557 - Y * 0.2040 + Z * 1.0570;

        // Negatieve waarden afkappen en normaliseren zodat de sterkste component 1 is.
        r = Math.Max(0, r); g = Math.Max(0, g); b = Math.Max(0, b);
        double max = Math.Max(r, Math.Max(g, b));
        if (max > 1) { r /= max; g /= max; b /= max; }

        return new Rgb(ToByte(Gamma(r)), ToByte(Gamma(g)), ToByte(Gamma(b)));
    }

    /// <summary>Kleurtemperatuur (mirek) naar een benaderende RGB-kleur voor de UI.</summary>
    public static Rgb MirekToRgb(int mirek)
    {
        double kelvin = 1_000_000.0 / Math.Max(mirek, 1);
        double t = kelvin / 100.0;
        double r, g, b;

        if (t <= 66)
        {
            r = 255;
            g = 99.4708025861 * Math.Log(t) - 161.1195681661;
            b = t <= 19 ? 0 : 138.5177312231 * Math.Log(t - 10) - 305.0447927307;
        }
        else
        {
            r = 329.698727446 * Math.Pow(t - 60, -0.1332047592);
            g = 288.1221695283 * Math.Pow(t - 60, -0.0755148492);
            b = 255;
        }

        return new Rgb(ToByte(r / 255.0), ToByte(g / 255.0), ToByte(b / 255.0));
    }

    /// <summary>h in graden (0-360), s en v van 0 tot 1.</summary>
    public static Rgb HsvToRgb(double h, double s, double v)
    {
        h = ((h % 360) + 360) % 360;
        double c = v * s;
        double x = c * (1 - Math.Abs(h / 60.0 % 2 - 1));
        double m = v - c;
        double r, g, b;
        if (h < 60) { r = c; g = x; b = 0; }
        else if (h < 120) { r = x; g = c; b = 0; }
        else if (h < 180) { r = 0; g = c; b = x; }
        else if (h < 240) { r = 0; g = x; b = c; }
        else if (h < 300) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }
        return new Rgb(ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    /// <summary>RGB naar (h 0-360, s 0-1, v 0-1).</summary>
    public static (double H, double S, double V) RgbToHsv(Rgb c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double d = max - min;
        double h = 0;
        if (d > 0)
        {
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }
        if (h < 0) h += 360;
        double s = max <= 0 ? 0 : d / max;
        return (h, s, max);
    }

    private static double Linear(double v) => v > 0.04045 ? Math.Pow((v + 0.055) / 1.055, 2.4) : v / 12.92;
    private static double Gamma(double v) => v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
    private static byte ToByte(double v) => (byte)Math.Round(Math.Max(0, Math.Min(1, v)) * 255);
}
