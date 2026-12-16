using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MediCarePharmacy.Business.Services;

namespace MediCarePharmacy.WPF.Converters;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? !b : true;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? !b : false;
}

/// <summary>true → Visible. Pass ConverterParameter=Invert to reverse.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        if (parameter is string s && s.Equals("Invert", StringComparison.OrdinalIgnoreCase)) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is Visibility.Visible;
}

/// <summary>null / empty string → Collapsed. Pass ConverterParameter=Invert to reverse.</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var hasValue = value is not null && !(value is string s && string.IsNullOrWhiteSpace(s));
        if (parameter is string p && p.Equals("Invert", StringComparison.OrdinalIgnoreCase)) hasValue = !hasValue;
        return hasValue ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Empty collection or zero → Visible when ConverterParameter=Empty, otherwise Collapsed.</summary>
public sealed class CountToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var count = value switch
        {
            int i => i,
            ICollection c => c.Count,
            _ => 0
        };
        var showWhenEmpty = parameter is string p && p.Equals("Empty", StringComparison.OrdinalIgnoreCase);
        return (count == 0) == showWhenEmpty ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Formats a decimal as money using the configured currency (e.g. "Rs. 1,250.00").</summary>
public sealed class CurrencyConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        decimal d => CurrencyFormatter.Format(d),
        double d => CurrencyFormatter.Format((decimal)d),
        int i => CurrencyFormatter.Format(i),
        _ => string.Empty
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Maps a status text to a semantic colour (green / orange / red / blue).</summary>
public sealed class StatusToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush Success = Freeze(Color.FromRgb(0x2E, 0x9E, 0x5B));
    private static readonly SolidColorBrush Warning = Freeze(Color.FromRgb(0xF0, 0x8C, 0x00));
    private static readonly SolidColorBrush Error = Freeze(Color.FromRgb(0xD6, 0x45, 0x45));
    private static readonly SolidColorBrush Info = Freeze(Color.FromRgb(0x2D, 0x7D, 0xD2));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value is bool active
            ? (active ? "active" : "inactive")
            : (value?.ToString() ?? string.Empty).Trim().ToLowerInvariant();
        var brush = text switch
        {
            "expired" or "out of stock" or "inactive" or "cancelled" or "voided" => Error,
            "expiring soon" or "low stock" or "pending" => Warning,
            "active" or "valid" or "in stock" or "received" or "completed" or "ok" => Success,
            _ => Info
        };
        if (parameter is string p && p.Equals("Light", StringComparison.OrdinalIgnoreCase))
        {
            var light = new SolidColorBrush(brush.Color) { Opacity = 0.14 };
            light.Freeze();
            return light;
        }
        return brush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
