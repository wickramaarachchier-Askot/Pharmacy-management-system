using System.Globalization;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Validators;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Business.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly ISettingsRepository _repository;
    private readonly IAuthorizationService _auth;
    private readonly IAuditService _audit;

    public SettingsService(ISettingsRepository repository, IAuthorizationService auth, IAuditService audit)
    {
        _repository = repository;
        _auth = auth;
        _audit = audit;
    }

    public PharmacySettings Current { get; private set; } = new();

    public async Task<PharmacySettings> LoadAsync()
    {
        var map = (await _repository.GetAllAsync()).ToDictionary(s => s.SettingKey, s => s.SettingValue, StringComparer.OrdinalIgnoreCase);
        string Get(string key, string fallback) => map.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;
        int GetInt(string key, int fallback) => int.TryParse(Get(key, ""), out var v) ? v : fallback;
        decimal GetDec(string key, decimal fallback) => decimal.TryParse(Get(key, ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : fallback;
        bool GetBool(string key, bool fallback) => bool.TryParse(Get(key, ""), out var v) ? v : fallback;

        var d = new PharmacySettings();
        Current = new PharmacySettings
        {
            PharmacyName = Get(nameof(PharmacySettings.PharmacyName), d.PharmacyName),
            PharmacyAddress = Get(nameof(PharmacySettings.PharmacyAddress), d.PharmacyAddress),
            PharmacyPhone = Get(nameof(PharmacySettings.PharmacyPhone), d.PharmacyPhone),
            PharmacyEmail = Get(nameof(PharmacySettings.PharmacyEmail), d.PharmacyEmail),
            PharmacyRegistrationNo = Get(nameof(PharmacySettings.PharmacyRegistrationNo), d.PharmacyRegistrationNo),
            ReceiptHeader = Get(nameof(PharmacySettings.ReceiptHeader), d.ReceiptHeader),
            ReceiptFooter = Get(nameof(PharmacySettings.ReceiptFooter), d.ReceiptFooter),
            ReceiptShowCustomer = GetBool(nameof(PharmacySettings.ReceiptShowCustomer), d.ReceiptShowCustomer),
            CurrencyCode = Get(nameof(PharmacySettings.CurrencyCode), d.CurrencyCode),
            CurrencySymbol = Get(nameof(PharmacySettings.CurrencySymbol), d.CurrencySymbol),
            ExpiryAlertDays = GetInt(nameof(PharmacySettings.ExpiryAlertDays), d.ExpiryAlertDays),
            DefaultReorderLevel = GetInt(nameof(PharmacySettings.DefaultReorderLevel), d.DefaultReorderLevel),
            LowStockAlertEnabled = GetBool(nameof(PharmacySettings.LowStockAlertEnabled), d.LowStockAlertEnabled),
            MaxCashierDiscountPercent = GetDec(nameof(PharmacySettings.MaxCashierDiscountPercent), d.MaxCashierDiscountPercent),
            MaxPharmacistDiscountPercent = GetDec(nameof(PharmacySettings.MaxPharmacistDiscountPercent), d.MaxPharmacistDiscountPercent)
        };
        Apply(Current);
        return Current.Clone();
    }

    public async Task SaveAsync(PharmacySettings s)
    {
        _auth.Demand(Permission.ManageSettings);

        var v = new ValidationResult();
        v.Required(nameof(s.PharmacyName), s.PharmacyName, "Pharmacy name", 150)
         .Required(nameof(s.PharmacyAddress), s.PharmacyAddress, "Pharmacy address", 250)
         .Required(nameof(s.PharmacyPhone), s.PharmacyPhone, "Contact number", 30)
         .Email(nameof(s.PharmacyEmail), s.PharmacyEmail)
         .MaxLength(nameof(s.ReceiptHeader), s.ReceiptHeader, "Receipt header", 200)
         .MaxLength(nameof(s.ReceiptFooter), s.ReceiptFooter, "Receipt footer", 300)
         .Required(nameof(s.CurrencySymbol), s.CurrencySymbol, "Currency symbol", 5);
        if (string.IsNullOrWhiteSpace(s.CurrencyCode) || s.CurrencyCode.Trim().Length != 3 || !s.CurrencyCode.Trim().All(char.IsLetter))
            v.Add(nameof(s.CurrencyCode), "Currency code must be a 3-letter ISO code (e.g. LKR).");
        if (s.ExpiryAlertDays is < 1 or > 730) v.Add(nameof(s.ExpiryAlertDays), "Expiry alert days must be between 1 and 730.");
        if (s.DefaultReorderLevel is < 0 or > 100000) v.Add(nameof(s.DefaultReorderLevel), "Default reorder level must be between 0 and 100,000.");
        if (s.MaxCashierDiscountPercent is < 0 or > 100) v.Add(nameof(s.MaxCashierDiscountPercent), "Discount must be between 0 and 100%.");
        if (s.MaxPharmacistDiscountPercent is < 0 or > 100) v.Add(nameof(s.MaxPharmacistDiscountPercent), "Discount must be between 0 and 100%.");
        v.ThrowIfInvalid();

        var values = new Dictionary<string, string>
        {
            [nameof(s.PharmacyName)] = s.PharmacyName.Trim(),
            [nameof(s.PharmacyAddress)] = s.PharmacyAddress.Trim(),
            [nameof(s.PharmacyPhone)] = s.PharmacyPhone.Trim(),
            [nameof(s.PharmacyEmail)] = s.PharmacyEmail?.Trim() ?? string.Empty,
            [nameof(s.PharmacyRegistrationNo)] = s.PharmacyRegistrationNo?.Trim() ?? string.Empty,
            [nameof(s.ReceiptHeader)] = s.ReceiptHeader?.Trim() ?? string.Empty,
            [nameof(s.ReceiptFooter)] = s.ReceiptFooter?.Trim() ?? string.Empty,
            [nameof(s.ReceiptShowCustomer)] = s.ReceiptShowCustomer.ToString().ToLowerInvariant(),
            [nameof(s.CurrencyCode)] = s.CurrencyCode.Trim().ToUpperInvariant(),
            [nameof(s.CurrencySymbol)] = s.CurrencySymbol.Trim(),
            [nameof(s.ExpiryAlertDays)] = s.ExpiryAlertDays.ToString(CultureInfo.InvariantCulture),
            [nameof(s.DefaultReorderLevel)] = s.DefaultReorderLevel.ToString(CultureInfo.InvariantCulture),
            [nameof(s.LowStockAlertEnabled)] = s.LowStockAlertEnabled.ToString().ToLowerInvariant(),
            [nameof(s.MaxCashierDiscountPercent)] = s.MaxCashierDiscountPercent.ToString(CultureInfo.InvariantCulture),
            [nameof(s.MaxPharmacistDiscountPercent)] = s.MaxPharmacistDiscountPercent.ToString(CultureInfo.InvariantCulture)
        };

        await _repository.SaveAsync(values);
        await _audit.LogAsync("Update", "SystemSettings", null, "System settings updated");
        await LoadAsync();
    }

    private static void Apply(PharmacySettings s)
    {
        CurrencyFormatter.Symbol = s.CurrencySymbol;
        CurrencyFormatter.Code = s.CurrencyCode;
        MedicineBatch.AlertDays = s.ExpiryAlertDays;
    }
}
