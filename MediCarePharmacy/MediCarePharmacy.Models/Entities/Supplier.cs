using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Models.Entities;

public class Supplier : IEntity
{
    public int SupplierId { get; set; }
    public int Id => SupplierId;
    public string SupplierCode { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string ContactPerson { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public override string ToString() => CompanyName;
}
