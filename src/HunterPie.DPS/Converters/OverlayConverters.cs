using HunterPie.Core.Game.Enums;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Point = System.Windows.Point;

namespace HunterPie.DPS.Converters;

public sealed class SecondsToTimeStringConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string format = parameter as string ?? @"hh\:mm\:ss";
        try
        {
            double seconds = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (double.IsNaN(seconds) || seconds < 0)
                seconds = 0;

            return TimeSpan.FromSeconds(seconds).ToString(format);
        }
        catch
        {
            return TimeSpan.Zero.ToString(format);
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class MaxDeathsToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int deaths && deaths > 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class DoubleFlooringConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null)
            return 0.0;

        try
        {
            return Math.Floor(System.Convert.ToDouble(value, CultureInfo.InvariantCulture));
        }
        catch
        {
            return 0.0;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class DoubleDecimalConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null)
            return 0;

        try
        {
            double val = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return Math.Clamp((int)(val % 1 * 100), 0, 99);
        }
        catch
        {
            return 0;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BrushOpacityConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not SolidColorBrush brush)
            return value;

        double opacity = 0.8;
        if (parameter is double d)
            opacity = d;
        else if (parameter is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            opacity = parsed;

        Color c = brush.Color;
        var result = new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(opacity, 0, 1) * 255), c.R, c.G, c.B));
        result.Freeze();
        return result;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class ParentSizePercentageConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length < 2
            || values[0] is not double parentSize
            || double.IsNaN(parentSize))
            return 0.0;

        double percentage = values[1] switch
        {
            double d => d,
            float f => f,
            int i => i,
            _ => 0.0
        };

        return Math.Max(0.0, parentSize * Math.Clamp(percentage, 0.0, 100.0) / 100.0);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class WeaponToIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Weapon weapon)
            return null;

        string? key = weapon switch
        {
            Weapon.Greatsword => "ICON_GREATSWORD",
            Weapon.SwordAndShield => "ICON_SWORDANDSHIELD",
            Weapon.DualBlades => "ICON_DUALBLADES",
            Weapon.Longsword => "ICON_LONGSWORD",
            Weapon.Hammer => "ICON_HAMMER",
            Weapon.HuntingHorn => "ICON_HUNTINGHORN",
            Weapon.Lance => "ICON_LANCE",
            Weapon.GunLance => "ICON_GUNLANCE",
            Weapon.SwitchAxe => "ICON_SWITCHAXE",
            Weapon.ChargeBlade => "ICON_CHARGEBLADE",
            Weapon.InsectGlaive => "ICON_INSECTGLAIVE",
            Weapon.Bow => "ICON_BOW",
            Weapon.HeavyBowgun => "ICON_HEAVYBOWGUN",
            Weapon.LightBowgun => "ICON_LIGHTBOWGUN",
            _ => null
        };

        return key is null ? null : System.Windows.Application.Current.TryFindResource(key);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class PlayerDamageBarGradientBrushConverter : IValueConverter
{
    private static readonly Color Transparent = Color.FromArgb(0, 0, 0, 0);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string hex || string.IsNullOrWhiteSpace(hex))
            return null;

        var color = (Color)ColorConverter.ConvertFromString(hex);
        var stops = new GradientStopCollection
        {
            new GradientStop(Transparent, 0),
            new GradientStop(color, 1)
        };
        stops.Freeze();

        var brush = new LinearGradientBrush(stops, new Point(0, 0), new Point(1.2, 0));
        brush.Freeze();
        return brush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class PlayerDamageBarCompGradientBrushConverter : IValueConverter
{
    private static readonly Color Transparent = Color.FromArgb(0, 0, 0, 0);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string hex || string.IsNullOrWhiteSpace(hex))
            return null;

        var color = (Color)ColorConverter.ConvertFromString(hex);
        Color analogous = ShiftHue(color, -41.5);
        var stops = new GradientStopCollection
        {
            new GradientStop(Transparent, 0),
            new GradientStop(analogous, 1)
        };
        stops.Freeze();

        var brush = new LinearGradientBrush(stops, new Point(0, 0), new Point(0, 1.2));
        brush.Freeze();
        return brush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static Color ShiftHue(Color rgb, double deltaHue)
    {
        double r = rgb.R / 255.0;
        double g = rgb.G / 255.0;
        double b = rgb.B / 255.0;

        double min = Math.Min(r, Math.Min(g, b));
        double max = Math.Max(r, Math.Max(g, b));
        double delta = max - min;
        double l = (max + min) / 2.0;

        double h = 0;
        double s = 0;

        if (Math.Abs(delta) >= 0.00001)
        {
            s = l < 0.5 ? delta / (max + min) : delta / (2.0 - max - min);

            double dR = (((max - r) / 6.0) + (delta / 2.0)) / delta;
            double dG = (((max - g) / 6.0) + (delta / 2.0)) / delta;
            double dB = (((max - b) / 6.0) + (delta / 2.0)) / delta;

            if (Math.Abs(r - max) < 0.00001) h = dB - dG;
            else if (Math.Abs(g - max) < 0.00001) h = (1.0 / 3.0) + dR - dB;
            else h = (2.0 / 3.0) + dG - dR;

            if (h < 0) h += 1.0;
            if (h > 1) h -= 1.0;
        }

        double shifted = ((h * 360.0) + deltaHue) % 360.0;
        if (shifted < 0) shifted += 360.0;
        double hNorm = shifted / 360.0;

        if (Math.Abs(s) < 0.00001)
        {
            byte v = System.Convert.ToByte(l * 255.0);
            return Color.FromArgb(rgb.A, v, v, v);
        }

        double v2 = l < 0.5 ? l * (1.0 + s) : l + s - (s * l);
        double v1 = (2.0 * l) - v2;

        return Color.FromArgb(
            rgb.A,
            System.Convert.ToByte(HueToRgb(v1, v2, hNorm + (1.0 / 3.0)) * 255.0),
            System.Convert.ToByte(HueToRgb(v1, v2, hNorm) * 255.0),
            System.Convert.ToByte(HueToRgb(v1, v2, hNorm - (1.0 / 3.0)) * 255.0)
        );
    }

    private static double HueToRgb(double v1, double v2, double vH)
    {
        if (vH < 0.0) vH += 1.0;
        if (vH > 1.0) vH -= 1.0;
        if (6.0 * vH < 1.0) return v1 + ((v2 - v1) * 6.0 * vH);
        if (2.0 * vH < 1.0) return v2;
        if (3.0 * vH < 2.0) return v1 + ((v2 - v1) * ((2.0 / 3.0) - vH) * 6.0);
        return v1;
    }
}
