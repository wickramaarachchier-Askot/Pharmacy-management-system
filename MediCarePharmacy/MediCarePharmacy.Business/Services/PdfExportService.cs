using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MediCarePharmacy.Business.Services;

/// <summary>Creates PDF reports and receipts with QuestPDF (Community licence).</summary>
public sealed class PdfExportService : IPdfExportService
{
    private const string Primary = "#173B69";
    private const string Secondary = "#2D7DD2";
    private const string Muted = "#6B7280";
    private const string RowAlt = "#F5F7FA";
    private const string Border = "#E5E7EB";

    private readonly ISettingsService _settings;

    static PdfExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public PdfExportService(ISettingsService settings) => _settings = settings;

    public void ExportReport(ReportTable report, string filePath)
    {
        var s = _settings.Current;
        var landscape = report.Columns.Count > 7;

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(landscape ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor("#1F2937"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(s.PharmacyName).FontSize(16).Bold().FontColor(Primary);
                            c.Item().Text(s.PharmacyAddress).FontColor(Muted);
                            c.Item().Text($"{s.PharmacyPhone}   {s.PharmacyEmail}").FontColor(Muted);
                        });
                        row.ConstantItem(260).Column(c =>
                        {
                            c.Item().AlignRight().Text(report.Title).FontSize(14).Bold().FontColor(Primary);
                            c.Item().AlignRight().Text(report.Subtitle).FontColor("#374151");
                            c.Item().AlignRight().Text($"Generated {report.GeneratedAt:yyyy-MM-dd HH:mm} by {report.GeneratedBy}").FontSize(8).FontColor(Muted);
                        });
                    });
                    col.Item().PaddingVertical(8).LineHorizontal(1.5f).LineColor(Primary);
                });

                page.Content().Column(col =>
                {
                    if (report.Rows.Count == 0)
                    {
                        col.Item().PaddingTop(30).AlignCenter().Text("No records found for the selected criteria.").Italic().FontColor(Muted);
                    }
                    else
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                foreach (var c in report.Columns)
                                    cols.RelativeColumn(c.Kind == ReportColumnKind.Text ? 2f : 1.3f);
                            });

                            table.Header(header =>
                            {
                                foreach (var c in report.Columns)
                                {
                                    var cell = header.Cell().Background(Primary).PaddingVertical(5).PaddingHorizontal(4);
                                    var text = IsNumeric(c.Kind) ? cell.AlignRight().Text(c.Header) : cell.Text(c.Header);
                                    text.FontColor("#FFFFFF").Bold();
                                }
                            });

                            for (var r = 0; r < report.Rows.Count; r++)
                            {
                                var background = r % 2 == 0 ? "#FFFFFF" : RowAlt;
                                var values = report.Rows[r];
                                for (var i = 0; i < report.Columns.Count; i++)
                                {
                                    var c = report.Columns[i];
                                    var value = ReportTable.FormatValue(i < values.Length ? values[i] : null, c.Kind);
                                    var cell = table.Cell().Background(background).BorderBottom(0.5f).BorderColor(Border).PaddingVertical(4).PaddingHorizontal(4);
                                    if (IsNumeric(c.Kind)) cell.AlignRight().Text(value);
                                    else cell.Text(value);
                                }
                            }
                        });
                    }

                    if (report.Summary.Count > 0)
                    {
                        col.Item().PaddingTop(14).AlignRight().Width(280).Border(1).BorderColor(Border).Padding(8).Column(sum =>
                        {
                            sum.Item().PaddingBottom(4).Text("Summary").Bold().FontColor(Primary);
                            foreach (var item in report.Summary)
                            {
                                sum.Item().Row(r =>
                                {
                                    r.RelativeItem().Text(item.Key).FontColor("#374151");
                                    r.AutoItem().Text(item.Value).Bold();
                                });
                            }
                        });
                    }
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text($"{s.PharmacyName} - MediCare Pharmacy Management System").FontSize(8).FontColor(Muted);
                    row.AutoItem().Text(t =>
                    {
                        t.DefaultTextStyle(x => x.FontSize(8).FontColor(Muted));
                        t.Span("Page ");
                        t.CurrentPageNumber();
                        t.Span(" of ");
                        t.TotalPages();
                    });
                });
            });
        }).GeneratePdf(filePath);
    }

    public void ExportReceipt(Sale sale, string filePath)
    {
        var s = _settings.Current;

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.ContinuousSize(226); // 80 mm thermal receipt width
                page.Margin(10);
                page.DefaultTextStyle(x => x.FontSize(8).FontColor("#111827"));

                page.Content().Column(col =>
                {
                    col.Item().AlignCenter().Text(s.PharmacyName).FontSize(12).Bold().FontColor(Primary);
                    if (!string.IsNullOrWhiteSpace(s.ReceiptHeader))
                        col.Item().AlignCenter().Text(s.ReceiptHeader).Italic().FontColor(Secondary);
                    col.Item().AlignCenter().Text(s.PharmacyAddress);
                    col.Item().AlignCenter().Text($"Tel: {s.PharmacyPhone}");
                    if (!string.IsNullOrWhiteSpace(s.PharmacyRegistrationNo))
                        col.Item().AlignCenter().Text($"Reg No: {s.PharmacyRegistrationNo}").FontSize(7);

                    col.Item().PaddingVertical(4).LineHorizontal(0.5f).LineColor(Muted);
                    col.Item().Text($"Invoice : {sale.InvoiceNumber}").Bold();
                    col.Item().Text($"Date    : {sale.SaleDate:yyyy-MM-dd HH:mm}");
                    col.Item().Text($"Cashier : {sale.CashierName}");
                    if (s.ReceiptShowCustomer)
                        col.Item().Text($"Customer: {sale.CustomerName}");
                    col.Item().PaddingVertical(4).LineHorizontal(0.5f).LineColor(Muted);

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.ConstantColumn(24);
                            c.RelativeColumn(1.5f);
                            c.RelativeColumn(1.7f);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Text("Item").Bold();
                            h.Cell().AlignRight().Text("Qty").Bold();
                            h.Cell().AlignRight().Text("Price").Bold();
                            h.Cell().AlignRight().Text("Amount").Bold();
                        });
                        foreach (var d in sale.Details)
                        {
                            table.Cell().PaddingTop(2).Column(c =>
                            {
                                c.Item().Text(d.MedicineName);
                                c.Item().Text($"Batch {d.BatchNumber}  Exp {d.ExpiryDate:yyyy-MM}").FontSize(6.5f).FontColor(Muted);
                            });
                            table.Cell().PaddingTop(2).AlignRight().Text(d.Quantity.ToString());
                            table.Cell().PaddingTop(2).AlignRight().Text(d.UnitPrice.ToString("N2"));
                            table.Cell().PaddingTop(2).AlignRight().Text(d.LineTotal.ToString("N2"));
                        }
                    });

                    col.Item().PaddingVertical(4).LineHorizontal(0.5f).LineColor(Muted);
                    AddTotalRow(col, "Sub total", sale.SubTotal.ToString("N2"));
                    if (sale.DiscountAmount > 0)
                        AddTotalRow(col, $"Discount ({sale.DiscountPercent:0.##}%)", "-" + sale.DiscountAmount.ToString("N2"));
                    AddTotalRow(col, $"TOTAL ({s.CurrencyCode})", sale.TotalAmount.ToString("N2"), bold: true);

                    if (sale.Payment is { } p)
                    {
                        col.Item().PaddingTop(4);
                        AddTotalRow(col, $"Paid by {p.PaymentMethod}", p.AmountTendered.ToString("N2"));
                        if (p.ChangeGiven > 0) AddTotalRow(col, "Change", p.ChangeGiven.ToString("N2"));
                        if (!string.IsNullOrWhiteSpace(p.ReferenceNumber)) AddTotalRow(col, "Reference", p.ReferenceNumber);
                    }

                    col.Item().PaddingVertical(6).LineHorizontal(0.5f).LineColor(Muted);
                    col.Item().AlignCenter().Text(s.ReceiptFooter).Italic();
                    col.Item().PaddingTop(4).AlignCenter().Text("Powered by MediCare PMS").FontSize(6).FontColor(Muted);
                });
            });
        }).GeneratePdf(filePath);
    }

    private static void AddTotalRow(ColumnDescriptor col, string label, string value, bool bold = false)
    {
        col.Item().Row(r =>
        {
            var l = r.RelativeItem().Text(label);
            var v = r.AutoItem().Text(value);
            if (bold)
            {
                l.Bold().FontSize(10);
                v.Bold().FontSize(10);
            }
        });
    }

    private static bool IsNumeric(ReportColumnKind kind) => kind is ReportColumnKind.Money or ReportColumnKind.Integer;
}
