using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;

namespace MediCarePharmacy.Business.Services;

/// <summary>
/// FEFO (First Expired, First Out) stock allocation.
/// Expired batches are never used; the earliest-expiring eligible batches are used first.
/// </summary>
public static class FefoAllocator
{
    public static List<BatchAllocation> Allocate(IEnumerable<MedicineBatch> batches, int quantity, DateTime today,
        IReadOnlyDictionary<int, int>? alreadyReserved = null)
    {
        if (quantity <= 0)
            throw new BusinessRuleException("Quantity must be a positive whole number.");

        var eligible = batches
            .Where(b => !b.IsExpiredOn(today) && b.AvailableQuantity > 0)
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.BatchId)
            .ToList();

        var remaining = quantity;
        var result = new List<BatchAllocation>();
        foreach (var batch in eligible)
        {
            var reserved = alreadyReserved is not null && alreadyReserved.TryGetValue(batch.BatchId, out var r) ? r : 0;
            var free = batch.AvailableQuantity - reserved;
            if (free <= 0) continue;

            var take = Math.Min(free, remaining);
            result.Add(new BatchAllocation
            {
                BatchId = batch.BatchId,
                MedicineId = batch.MedicineId,
                MedicineName = batch.MedicineName,
                BatchNumber = batch.BatchNumber,
                ExpiryDate = batch.ExpiryDate,
                Quantity = take,
                AvailableQuantity = batch.AvailableQuantity,
                UnitPrice = batch.SellingPrice
            });
            remaining -= take;
            if (remaining == 0) break;
        }

        if (remaining > 0)
        {
            var available = quantity - remaining;
            throw new BusinessRuleException(available == 0
                ? "Insufficient stock: there is no unexpired stock available for this medicine."
                : $"Insufficient stock: only {available} unit(s) of unexpired stock are available.");
        }
        return result;
    }
}

/// <summary>Money calculations for the POS. All amounts are rounded to 2 decimals (away from zero).</summary>
public static class SaleCalculator
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static SaleTotals Calculate(IEnumerable<SaleLineRequest> lines, decimal discountPercent)
    {
        if (discountPercent is < 0 or > 100)
            throw new BusinessRuleException("Discount must be between 0% and 100%.");

        var subTotal = 0m;
        foreach (var line in lines)
        {
            if (line.Quantity <= 0) throw new BusinessRuleException($"Quantity for {line.MedicineName} must be a positive whole number.");
            if (line.UnitPrice < 0) throw new BusinessRuleException($"Price for {line.MedicineName} cannot be negative.");
            subTotal += Round(line.UnitPrice * line.Quantity);
        }

        var discount = Round(subTotal * discountPercent / 100m);
        return new SaleTotals(subTotal, discount, subTotal - discount);
    }

    /// <summary>Validates a payment and returns the change to give back (cash only).</summary>
    public static decimal ValidatePayment(PaymentMethod method, decimal total, decimal amountTendered, string? reference)
    {
        if (total < 0) throw new BusinessRuleException("The sale total cannot be negative.");

        if (method == PaymentMethod.Cash)
        {
            if (amountTendered < 0) throw new BusinessRuleException("Amount tendered cannot be negative.");
            if (amountTendered < total)
                throw new BusinessRuleException($"Amount tendered ({amountTendered:N2}) is less than the total ({total:N2}).");
            if (amountTendered > total + 1_000_000m)
                throw new BusinessRuleException("Amount tendered looks incorrect. Please check the amount.");
            return Round(amountTendered - total);
        }

        if (string.IsNullOrWhiteSpace(reference) || reference.Trim().Length < 4)
            throw new BusinessRuleException(method == PaymentMethod.Card
                ? "Enter the card approval code or last 4 digits (at least 4 characters)."
                : "Enter the transaction reference number (at least 4 characters).");
        if (reference.Trim().Length > 50)
            throw new BusinessRuleException("The payment reference cannot exceed 50 characters.");
        return 0m;
    }

    public static decimal MaxDiscountFor(UserRole role, PharmacySettings settings) => role switch
    {
        UserRole.Administrator => 100m,
        UserRole.Pharmacist => settings.MaxPharmacistDiscountPercent,
        UserRole.Cashier => settings.MaxCashierDiscountPercent,
        _ => 0m
    };
}
