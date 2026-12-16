using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Models.DTOs;

public class ReportColumn
{
    public ReportColumnKind Kind { get; set; } = ReportColumnKind.Text;
    public string Header { get; set; } = string.Empty;
    public bool IncludeInTotals { get; set; }

    public ReportColumn() { }
    public ReportColumn(string header, ReportColumnKind kind, bool includeInTotals = false)
    {
        Header = header;
        Kind = kind;
        IncludeInTotals = includeInTotals;
    }
}

/// <summary>Generic tabular report used for preview, PDF export and printing.</summary>
public class ReportTable
{
    public ReportType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; } = DateTime.Now;
    public string GeneratedBy { get; set; } = string.Empty;
    public List<ReportColumn> Columns { get; set; } = new();
    public List<object?[]> Rows { get; set; } = new();
    public List<KeyValuePair<string, string>> Summary { get; set; } = new();

    public static string FormatValue(object? value, ReportColumnKind kind) => value switch
    {
        null or DBNull => string.Empty,
        DateTime dt when kind == ReportColumnKind.Date => dt.ToString("yyyy-MM-dd"),
        DateTime dt => dt.ToString("yyyy-MM-dd HH:mm"),
        decimal d when kind == ReportColumnKind.Money => d.ToString("N2"),
        decimal d => d.ToString("0.##"),
        double d => d.ToString("N2"),
        _ => Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty
    };
}
