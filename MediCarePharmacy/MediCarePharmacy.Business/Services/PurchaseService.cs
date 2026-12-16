using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Validators;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;
using MediCarePharmacy.Models.Interfaces;
using Microsoft.Extensions.Logging;

namespace MediCarePharmacy.Business.Services;

public sealed class PurchaseService : IPurchaseService
{
    private readonly IPurchaseRepository _repo;
    private readonly IMedicineRepository _medicines;
    private readonly IAuthorizationService _auth;
    private readonly ISessionService _session;
    private readonly IClock _clock;
    private readonly ILogger<PurchaseService> _logger;

    public PurchaseService(IPurchaseRepository repo, IMedicineRepository medicines, IAuthorizationService auth,
        ISessionService session, IClock clock, ILogger<PurchaseService> logger)
    {
        _repo = repo;
        _medicines = medicines;
        _auth = auth;
        _session = session;
        _clock = clock;
        _logger = logger;
    }

    public Task<List<Purchase>> GetAllAsync(PurchaseFilter filter)
    {
        _auth.Demand(Permission.ManagePurchases);
        if (filter.From.Date > filter.To.Date)
            throw new BusinessRuleException("The 'From' date must be on or before the 'To' date.");
        return _repo.GetAllAsync(filter);
    }

    public Task<Purchase?> GetByIdAsync(int purchaseId)
    {
        _auth.Demand(Permission.ManagePurchases);
        return _repo.GetByIdAsync(purchaseId);
    }

    public Task<List<Medicine>> GetMedicinesForPurchaseAsync()
    {
        _auth.Demand(Permission.ManagePurchases);
        return _medicines.GetAllAsync(new MedicineFilter { Status = "Active" });
    }

    public async Task<Purchase> CreateAsync(Purchase purchase)
    {
        _auth.Demand(Permission.ManagePurchases);
        foreach (var d in purchase.Details)
            d.BatchNumber = d.BatchNumber?.Trim().ToUpperInvariant() ?? string.Empty;
        purchase.InvoiceNumber = purchase.InvoiceNumber?.Trim() ?? string.Empty;

        PurchaseValidator.Validate(purchase, _clock.Today).ThrowIfInvalid();

        if (await _repo.InvoiceExistsAsync(purchase.SupplierId, purchase.InvoiceNumber))
            throw new ValidationFailedException(new Dictionary<string, string>
            {
                [nameof(Purchase.InvoiceNumber)] = "This supplier invoice has already been recorded (duplicate invoice)."
            });

        var created = await _repo.CreateAsync(purchase, _session.CurrentUserId);
        _logger.LogInformation("Purchase {PurchaseNumber} created by user {UserId}", created.PurchaseNumber, _session.CurrentUserId);
        return created;
    }

    public async Task ReceiveAsync(int purchaseId)
    {
        _auth.Demand(Permission.ManagePurchases);
        _auth.Demand(Permission.ManageInventory);
        await _repo.ReceiveAsync(purchaseId, _session.CurrentUserId);
        _logger.LogInformation("Purchase {PurchaseId} received by user {UserId}", purchaseId, _session.CurrentUserId);
    }

    public async Task CancelAsync(int purchaseId)
    {
        _auth.Demand(Permission.ManagePurchases);
        await _repo.CancelAsync(purchaseId, _session.CurrentUserId);
    }
}
