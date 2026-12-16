using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Models.Entities;

public class Customer : IEntity
{
    public int CustomerId { get; set; }
    public int Id => CustomerId;
    public string CustomerCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Address { get; set; }
    public DateTime CreatedAt { get; set; }
    public int TotalVisits { get; set; }
    public decimal TotalSpent { get; set; }
    public string DisplayName => $"{CustomerName} - {Phone}";
    public override string ToString() => DisplayName;
}
