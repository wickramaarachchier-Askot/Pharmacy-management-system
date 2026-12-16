using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Models.DTOs;

/// <summary>A cart line sent from the POS to the sales service.</summary>
public class SaleLineRequest
{
    public int MedicineId { get; set; }
    public string MedicineName { get; set; } = string.Empty;
    public int BatchId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class SaleRequest
{
    public int? CustomerId { get; set; }
    public List<SaleLineRequest> Lines { get; set; } = new();
    public decimal DiscountPercent { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
    public decimal AmountTendered { get; set; }
    public string? ReferenceNumber { get; set; }
}

/// <summary>Fully validated sale passed to the data layer for the database transaction.</summary>
public class SaleCreateModel
{
    public int UserId { get; set; }
    public int? CustomerId { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public List<SaleLineRequest> Lines { get; set; } = new();
    public string PaymentMethod { get; set; } = "Cash";
    public decimal AmountPaid { get; set; }
    public decimal AmountTendered { get; set; }
    public decimal ChangeGiven { get; set; }
    public string? ReferenceNumber { get; set; }
}

public class SaleCreateResult
{
    public int SaleId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime SaleDate { get; set; }
}

public readonly record struct SaleTotals(decimal SubTotal, decimal DiscountAmount, decimal Total);

/// <summary>Quantity taken from one batch (result of FEFO allocation).</summary>
public class BatchAllocation
{
    public int BatchId { get; set; }
    public int MedicineId { get; set; }
    public string MedicineName { get; set; } = string.Empty;
    public string BatchNumber { get; set; } = string.Empty;
    public DateTime ExpiryDate { get; set; }
    public int Quantity { get; set; }
    public int AvailableQuantity { get; set; }
    public decimal UnitPrice { get; set; }
}
