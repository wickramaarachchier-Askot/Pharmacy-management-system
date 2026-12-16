namespace MediCarePharmacy.Models.DTOs;

/// <summary>Strongly typed view of dbo.SystemSettings.</summary>
public class PharmacySettings
{
    public string PharmacyName { get; set; } = "MediCare Pharmacy";
    public string PharmacyAddress { get; set; } = string.Empty;
    public string PharmacyPhone { get; set; } = string.Empty;
    public string PharmacyEmail { get; set; } = string.Empty;
    public string PharmacyRegistrationNo { get; set; } = string.Empty;
    public string ReceiptHeader { get; set; } = string.Empty;
    public string ReceiptFooter { get; set; } = "Thank you!";
    public bool ReceiptShowCustomer { get; set; } = true;
    public string CurrencyCode { get; set; } = "LKR";
    public string CurrencySymbol { get; set; } = "Rs.";
    public int ExpiryAlertDays { get; set; } = 90;
    public int DefaultReorderLevel { get; set; } = 20;
    public bool LowStockAlertEnabled { get; set; } = true;
    public decimal MaxCashierDiscountPercent { get; set; } = 10;
    public decimal MaxPharmacistDiscountPercent { get; set; } = 15;

    public PharmacySettings Clone() => (PharmacySettings)MemberwiseClone();
}

public class AuthResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public Entities.User? User { get; init; }

    public static AuthResult Ok(Entities.User user) => new() { Success = true, User = user, Message = "Login successful." };
    public static AuthResult Fail(string message) => new() { Success = false, Message = message };
}
