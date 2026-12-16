using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Models.Entities;

public class MedicineBatch : IEntity
{
    public int BatchId { get; set; }
    public int Id => BatchId;
    public int MedicineId { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string BatchNumber { get; set; } = string.Empty;
    public int? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public int AvailableQuantity { get; set; }
    public DateTime ManufacturingDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public DateTime ReceivedDate { get; set; }

    /// <summary>Number of days before expiry that a batch is flagged "Expiring soon" (from System Settings).</summary>
    public static int AlertDays { get; set; } = 90;

    /// <summary>A batch is expired on and after its expiry date.</summary>
    public bool IsExpiredOn(DateTime today) => ExpiryDate.Date <= today.Date;

    public bool IsExpired => IsExpiredOn(DateTime.Today);
    public int DaysToExpiry => (ExpiryDate.Date - DateTime.Today).Days;

    public string ExpiryStatus =>
        IsExpired ? "Expired" :
        DaysToExpiry <= AlertDays ? "Expiring soon" :
        "Valid";

    public string DisplayName => $"{BatchNumber}  |  Exp {ExpiryDate:yyyy-MM-dd}  |  Qty {AvailableQuantity}";
    public override string ToString() => DisplayName;
}
