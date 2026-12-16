using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Models.DTOs;

public class MedicineFilter
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public string? Manufacturer { get; set; }
    public string? Status { get; set; }
}

public class BatchFilter
{
    public string? Search { get; set; }
    public int? MedicineId { get; set; }
    public BatchStatusFilter Status { get; set; } = BatchStatusFilter.All;
    public int ExpiryAlertDays { get; set; } = 90;
}

public class PurchaseFilter
{
    public DateTime From { get; set; } = DateTime.Today.AddMonths(-3);
    public DateTime To { get; set; } = DateTime.Today;
    public int? SupplierId { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
}
