using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Models.Entities;

public class Category : IEntity
{
    public int CategoryId { get; set; }
    public int Id => CategoryId;
    public string CategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int MedicineCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public override string ToString() => CategoryName;
}
