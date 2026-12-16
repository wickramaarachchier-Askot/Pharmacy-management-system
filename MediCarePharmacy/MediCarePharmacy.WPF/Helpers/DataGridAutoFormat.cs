using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace MediCarePharmacy.WPF.Helpers;

/// <summary>
/// Formats auto-generated DataGrid columns (used by the report preview):
/// money with two decimals and right alignment, dates as yyyy-MM-dd.
/// </summary>
public static class DataGridAutoFormat
{
    public static readonly DependencyProperty EnableProperty =
        DependencyProperty.RegisterAttached("Enable", typeof(bool), typeof(DataGridAutoFormat), new PropertyMetadata(false, OnEnableChanged));

    public static bool GetEnable(DependencyObject d) => (bool)d.GetValue(EnableProperty);
    public static void SetEnable(DependencyObject d, bool value) => d.SetValue(EnableProperty, value);

    private static void OnEnableChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid grid) return;
        grid.AutoGeneratingColumn -= OnAutoGeneratingColumn;
        if ((bool)e.NewValue) grid.AutoGeneratingColumn += OnAutoGeneratingColumn;
    }

    private static void OnAutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        if (e.Column is not DataGridBoundColumn { Binding: Binding binding } column) return;
        var header = e.PropertyName;
        var type = Nullable.GetUnderlyingType(e.PropertyType) ?? e.PropertyType;

        if (type == typeof(DateTime))
        {
            binding.StringFormat = header.Contains("Time", StringComparison.OrdinalIgnoreCase) ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd";
        }
        else if (type == typeof(decimal) || type == typeof(double))
        {
            binding.StringFormat = "N2";
            column.ElementStyle = RightAligned();
        }
        else if (type == typeof(int) || type == typeof(long))
        {
            column.ElementStyle = RightAligned();
        }
    }

    private static Style RightAligned()
    {
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
        style.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
        return style;
    }
}
