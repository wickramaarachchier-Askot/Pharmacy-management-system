using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;
using MediCarePharmacy.Models.Interfaces;
using Microsoft.Extensions.Logging;

namespace MediCarePharmacy.Business.Services;

public sealed class SalesService : ISalesService
{
    private readonly ISaleRepository _sales;
    private readonly IMedicineRepository _medicines;
    private readonly IBatchRepository _batches;
    private readonly ICustomerRepository _customers;
    private readonly IAuthorizationService _auth;
    private readonly ISessionService _session;
    private readonly ISettingsService _settings;
    private readonly IClock _clock;
    private readonly ILogger<SalesService> _logger;

    public SalesService(ISaleRepository sales, IMedicineRepository medicines, IBatchRepository batches, ICustomerRepository customers,
        IAuthorizationService auth, ISessionService session, ISettingsService settings, IClock clock, ILogger<SalesService> logger)
    {
        _sales = sales;
        _medicines = medicines;
        _batches = batches;
        _customers = customers;
        _auth = auth;
        _session = session;
        _settings = settings;
        _clock = clock;
        _logger = logger;
    }

    public Task<List<Medicine>> SearchMedicinesAsync(string? search)
    {
        _auth.Demand(Permission.ProcessSales);
        return _medicines.SearchSellableAsync(search);
    }

    public Task<List<MedicineBatch>> GetSellableBatchesAsync(int medicineId)
    {
        _auth.Demand(Permission.ProcessSales);
        return _batches.GetSellableBatchesAsync(medicineId);
    }

    public async Task<List<BatchAllocation>> AllocateAsync(int medicineId, int quantity, IReadOnlyDictionary<int, int> alreadyInCart)
    {
        _auth.Demand(Permission.ProcessSales);
        var batches = await _batches.GetSellableBatchesAsync(medicineId);
        return FefoAllocator.Allocate(batches, quantity, _clock.Today, alreadyInCart);
    }

    public Task<List<Customer>> SearchCustomersAsync(string? search)
    {
        _auth.Demand(Permission.ProcessSales);
        return _customers.GetAllAsync(search);
    }

    public SaleTotals CalculateTotals(IEnumerable<SaleLineRequest> lines, decimal discountPercent)
        => SaleCalculator.Calculate(lines, discountPercent);

    public decimal GetMaxDiscountPercent()
        => _session.CurrentRole is { } role ? SaleCalculator.MaxDiscountFor(role, _settings.Current) : 0m;

    public async Task<Sale> CompleteSaleAsync(SaleRequest request)
    {
        _auth.Demand(Permission.ProcessSales);

        if (request.Lines.Count == 0)
            throw new BusinessRuleException("The cart is empty. Add at least one medicine.");

        var maxDiscount = GetMaxDiscountPercent();
        if (request.DiscountPercent < 0)
            throw new BusinessRuleException("Discount cannot be negative.");
        if (request.DiscountPercent > maxDiscount)
            throw new BusinessRuleException($"You are authorised to give a maximum discount of {maxDiscount:0.##}%.");

        // Client-side check against current stock (the database transaction re-checks under lock).
        foreach (var group in request.Lines.GroupBy(l => l.BatchId))
        {
            var batch = await _batches.GetByIdAsync(group.Key)
                        ?? throw new BusinessRuleException("A batch in the cart no longer exists. Please remove it and try again.");
            var requested = group.Sum(l => l.Quantity);
            if (batch.IsExpiredOn(_clock.Today))
                throw new BusinessRuleException($"{batch.MedicineName} batch {batch.BatchNumber} has expired and cannot be sold.");
            if (batch.AvailableQuantity < requested)
                throw new BusinessRuleException($"Insufficient stock for {batch.MedicineName} batch {batch.BatchNumber}: {batch.AvailableQuantity} available, {requested} in cart.");
        }

        var totals = SaleCalculator.Calculate(request.Lines, request.DiscountPercent);
        var change = SaleCalculator.ValidatePayment(request.PaymentMethod, totals.Total, request.AmountTendered, request.ReferenceNumber);

        var model = new SaleCreateModel
        {
            UserId = _session.CurrentUserId,
            CustomerId = request.CustomerId,
            SubTotal = totals.SubTotal,
            DiscountPercent = request.DiscountPercent,
            DiscountAmount = totals.DiscountAmount,
            TotalAmount = totals.Total,
            Lines = request.Lines,
            PaymentMethod = request.PaymentMethod.ToString(),
            AmountPaid = totals.Total,
            AmountTendered = request.PaymentMethod == PaymentMethod.Cash ? request.AmountTendered : totals.Total,
            ChangeGiven = change,
            ReferenceNumber = request.PaymentMethod == PaymentMethod.Cash ? null : request.ReferenceNumber?.Trim()
        };

        var result = await _sales.CreateSaleAsync(model);
        _logger.LogInformation("Sale {Invoice} completed by user {UserId}: {Total}", result.InvoiceNumber, model.UserId, model.TotalAmount);

        return await _sales.GetByIdAsync(result.SaleId)
               ?? throw new BusinessRuleException("The sale was saved but could not be reloaded for the receipt.");
    }

    public Task<Sale?> GetSaleAsync(int saleId)
    {
        _auth.DemandAny(Permission.ProcessSales, Permission.ViewSalesReports, Permission.ManageCustomers);
        return _sales.GetByIdAsync(saleId);
    }
}
