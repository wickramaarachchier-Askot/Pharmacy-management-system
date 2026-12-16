using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Models.Entities;

public class Medicine : IEntity
{
    public int MedicineId { get; set; }
    public int Id => MedicineId;
    /// <summary>User-facing unique medicine ID, e.g. MED-0001.</summary>
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string GenericName { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public int ReorderLevel { get; set; }
    public string Status { get; set; } = "Active";
    public int SellableStock { get; set; }
    public int ExpiredStock { get; set; }
    public int BatchCount { get; set; }
    public DateTime? NextExpiry { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool IsActive => Status == "Active";
    public bool IsLowStock => SellableStock <= ReorderLevel;
    public string StockStatus => SellableStock == 0 ? "Out of stock" : IsLowStock ? "Low stock" : "In stock";
    public string DisplayName => $"{MedicineName} ({MedicineCode})";
    public override string ToString() => DisplayName;
}
