using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace HueDesk.Controls;

/// <summary>Visible als de waarde gelijk is aan de parameter (bv. Screen = Home).</summary>
public class EqualsToVisibilityConverter : IValueConverter
{
    /// <summary>Parameter mag meerdere waarden bevatten, gescheiden door "|" (bv. "Room|Settings").</summary>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (parameter?.ToString() ?? "").Split('|').Contains(value?.ToString() ?? "") ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Visible als de waarde niet null is. Met parameter "invert" omgekeerd.</summary>
public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool visible = value != null && !(value is string s && s.Length == 0);
        if (parameter as string == "invert") visible = !visible;
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>bool naar Visibility. Met parameter "invert" omgekeerd.</summary>
public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool b = value is true;
        if (parameter as string == "invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>0-100 % naar tekst zoals "75%".</summary>
public class PercentConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double d ? $"{Math.Round(d)}%" : "";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
