using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Models.Entities;

public class Purchase : IEntity
{
    public int PurchaseId { get; set; }
    public int Id => PurchaseId;
    public string PurchaseNumber { get; set; } = string.Empty;
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime PurchaseDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "Pending";
    public string? Notes { get; set; }
    public int CreatedBy { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public string? ReceivedByName { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public int ItemCount { get; set; }
    public List<PurchaseDetail> Details { get; set; } = new();

    public bool IsPending => Status == "Pending";
}

public class PurchaseDetail
{
    public int PurchaseDetailId { get; set; }
    public int PurchaseId { get; set; }
    public int MedicineId { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string BatchNumber { get; set; } = string.Empty;
    public DateTime ManufacturingDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal LineTotal => Math.Round(Quantity * UnitCost, 2, MidpointRounding.AwayFromZero);
    public int? BatchId { get; set; }
}
