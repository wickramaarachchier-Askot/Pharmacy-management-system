using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.WPF.Services;

/// <summary>Builds printable FlowDocuments for reports and receipts and sends them to a printer.</summary>
public interface IPrintService
{
    FlowDocument BuildReceipt(Sale sale);
    bool PrintReceipt(Sale sale);
    bool PrintReport(ReportTable report);
}

public sealed class PrintService : IPrintService
{
    private static readonly Brush Navy = new SolidColorBrush(Color.FromRgb(0x17, 0x3B, 0x69));
    private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x6B, 0x72, 0x80));
    private static readonly Brush HeaderBg = new SolidColorBrush(Color.FromRgb(0x17, 0x3B, 0x69));
    private static readonly Brush AltRow = new SolidColorBrush(Color.FromRgb(0xF5, 0xF7, 0xFA));

    private readonly ISettingsService _settings;

    public PrintService(ISettingsService settings) => _settings = settings;

    public FlowDocument BuildReceipt(Sale sale)
    {
        var s = _settings.Current;
        var doc = new FlowDocument
        {
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11,
            PagePadding = new Thickness(16),
            ColumnWidth = 300,
            PageWidth = 320,
            TextAlignment = TextAlignment.Left
        };

        doc.Blocks.Add(new Paragraph(new Bold(new Run(s.PharmacyName))) { TextAlignment = TextAlignment.Center, FontSize = 15, Foreground = Navy, Margin = new Thickness(0) });
        if (!string.IsNullOrWhiteSpace(s.ReceiptHeader))
            doc.Blocks.Add(Centered(s.ReceiptHeader, italic: true));
        doc.Blocks.Add(Centered(s.PharmacyAddress));
        doc.Blocks.Add(Centered($"Tel: {s.PharmacyPhone}"));
        doc.Blocks.Add(Separator());

        doc.Blocks.Add(Line($"Invoice : {sale.InvoiceNumber}", bold: true));
        doc.Blocks.Add(Line($"Date    : {sale.SaleDate:yyyy-MM-dd HH:mm}"));
        doc.Blocks.Add(Line($"Cashier : {sale.CashierName}"));
        if (s.ReceiptShowCustomer) doc.Blocks.Add(Line($"Customer: {sale.CustomerName}"));
        doc.Blocks.Add(Separator());

        var table = new Table { CellSpacing = 0 };
        table.Columns.Add(new TableColumn { Width = new GridLength(3, GridUnitType.Star) });
        table.Columns.Add(new TableColumn { Width = new GridLength(0.6, GridUnitType.Star) });
        table.Columns.Add(new TableColumn { Width = new GridLength(1.4, GridUnitType.Star) });
        var group = new TableRowGroup();
        group.Rows.Add(Row(true, "Item", "Qty", "Amount"));
        foreach (var d in sale.Details)
        {
            group.Rows.Add(Row(false, d.MedicineName, d.Quantity.ToString(), d.LineTotal.ToString("N2")));
            var sub = new TableRow();
            sub.Cells.Add(new TableCell(new Paragraph(new Run($"  {d.UnitPrice:N2} x {d.Quantity}  |  {d.BatchNumber}")) { FontSize = 9, Foreground = Muted, Margin = new Thickness(0) }) { ColumnSpan = 3 });
            group.Rows.Add(sub);
        }
        table.RowGroups.Add(group);
        doc.Blocks.Add(table);
        doc.Blocks.Add(Separator());

        doc.Blocks.Add(Amount("Sub total", sale.SubTotal.ToString("N2")));
        if (sale.DiscountAmount > 0) doc.Blocks.Add(Amount($"Discount ({sale.DiscountPercent:0.##}%)", "-" + sale.DiscountAmount.ToString("N2")));
        var total = Amount($"TOTAL ({s.CurrencyCode})", sale.TotalAmount.ToString("N2"));
        total.FontWeight = FontWeights.Bold;
        total.FontSize = 14;
        doc.Blocks.Add(total);

        if (sale.Payment is { } p)
        {
            doc.Blocks.Add(Amount($"Paid ({p.PaymentMethod})", p.AmountTendered.ToString("N2")));
            if (p.ChangeGiven > 0) doc.Blocks.Add(Amount("Change", p.ChangeGiven.ToString("N2")));
            if (!string.IsNullOrWhiteSpace(p.ReferenceNumber)) doc.Blocks.Add(Amount("Reference", p.ReferenceNumber));
        }

        doc.Blocks.Add(Separator());
        doc.Blocks.Add(Centered(s.ReceiptFooter, italic: true));
        return doc;
    }

    public bool PrintReceipt(Sale sale)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return false;
        var doc = BuildReceipt(sale);
        doc.PageHeight = dialog.PrintableAreaHeight;
        dialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, $"Receipt {sale.InvoiceNumber}");
        return true;
    }

    public bool PrintReport(ReportTable report)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return false;

        var s = _settings.Current;
        var doc = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10,
            PageWidth = dialog.PrintableAreaWidth,
            PageHeight = dialog.PrintableAreaHeight,
            PagePadding = new Thickness(40),
            ColumnWidth = dialog.PrintableAreaWidth
        };

        doc.Blocks.Add(new Paragraph(new Bold(new Run(s.PharmacyName))) { FontSize = 16, Foreground = Navy, Margin = new Thickness(0) });
        doc.Blocks.Add(new Paragraph(new Run($"{s.PharmacyAddress}  |  {s.PharmacyPhone}")) { Foreground = Muted, Margin = new Thickness(0, 0, 0, 8) });
        doc.Blocks.Add(new Paragraph(new Bold(new Run(report.Title))) { FontSize = 14, Margin = new Thickness(0) });
        doc.Blocks.Add(new Paragraph(new Run($"{report.Subtitle}   •   Generated {report.GeneratedAt:yyyy-MM-dd HH:mm} by {report.GeneratedBy}")) { Foreground = Muted });

        var table = new Table { CellSpacing = 0, BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(0.5) };
        foreach (var c in report.Columns)
            table.Columns.Add(new TableColumn { Width = new GridLength(c.Kind == ReportColumnKind.Text ? 2 : 1.3, GridUnitType.Star) });

        var group = new TableRowGroup();
        var header = new TableRow { Background = HeaderBg };
        foreach (var c in report.Columns)
            header.Cells.Add(Cell(c.Header, IsNumeric(c.Kind), Brushes.White, bold: true));
        group.Rows.Add(header);

        for (var r = 0; r < report.Rows.Count; r++)
        {
            var row = new TableRow { Background = r % 2 == 0 ? Brushes.White : AltRow };
            for (var i = 0; i < report.Columns.Count; i++)
            {
                var c = report.Columns[i];
                row.Cells.Add(Cell(ReportTable.FormatValue(report.Rows[r][i], c.Kind), IsNumeric(c.Kind), Brushes.Black));
            }
            group.Rows.Add(row);
        }
        table.RowGroups.Add(group);
        doc.Blocks.Add(table);

        foreach (var item in report.Summary)
            doc.Blocks.Add(new Paragraph(new Run($"{item.Key}: {item.Value}")) { TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 2, 0, 0), FontWeight = FontWeights.SemiBold });

        dialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, report.Title);
        return true;
    }

    private static bool IsNumeric(ReportColumnKind kind) => kind is ReportColumnKind.Money or ReportColumnKind.Integer;

    private static TableCell Cell(string text, bool alignRight, Brush foreground, bool bold = false)
        => new(new Paragraph(new Run(text)) { Margin = new Thickness(0), TextAlignment = alignRight ? TextAlignment.Right : TextAlignment.Left })
        {
            Padding = new Thickness(4, 3, 4, 3),
            Foreground = foreground,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            BorderBrush = Brushes.LightGray,
            BorderThickness = new Thickness(0, 0, 0, 0.5)
        };

    private static TableRow Row(bool header, params string[] values)
    {
        var row = new TableRow();
        for (var i = 0; i < values.Length; i++)
        {
            var p = new Paragraph(new Run(values[i])) { Margin = new Thickness(0), TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right };
            if (header) p.FontWeight = FontWeights.Bold;
            row.Cells.Add(new TableCell(p));
        }
        return row;
    }

    private static Paragraph Centered(string text, bool italic = false)
        => new(new Run(text)) { TextAlignment = TextAlignment.Center, Margin = new Thickness(0), FontStyle = italic ? FontStyles.Italic : FontStyles.Normal };

    private static Paragraph Line(string text, bool bold = false)
        => new(new Run(text)) { Margin = new Thickness(0), FontWeight = bold ? FontWeights.Bold : FontWeights.Normal };

    private static Paragraph Separator() => new(new Run(new string('-', 38))) { Margin = new Thickness(0, 2, 0, 2), Foreground = Muted };

    private static Paragraph Amount(string label, string value)
    {
        var p = new Paragraph { Margin = new Thickness(0) };
        p.Inlines.Add(new Run(label.PadRight(24)));
        p.Inlines.Add(new Run(value.PadLeft(14)));
        return p;
    }
}
