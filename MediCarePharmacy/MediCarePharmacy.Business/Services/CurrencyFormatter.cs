namespace MediCarePharmacy.Business.Services;

/// <summary>Formats money using the currency configured in System Settings (default LKR / Rs.).</summary>
public static class CurrencyFormatter
{
    public static string Symbol { get; set; } = "Rs.";
    public static string Code { get; set; } = "LKR";

    public static string Format(decimal amount) => $"{Symbol} {amount:N2}";
}
