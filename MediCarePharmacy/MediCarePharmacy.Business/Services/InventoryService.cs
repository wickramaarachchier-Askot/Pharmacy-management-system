using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Validators;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;
using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Business.Services;

public sealed class InventoryService : IInventoryService
{
    private readonly IBatchRepository _batches;
    private readonly IMedicineRepository _medicines;
    private readonly IAuthorizationService _auth;
    private readonly IAuditService _audit;
    private readonly ISettingsService _settings;
    private readonly IClock _clock;

    public InventoryService(IBatchRepository batches, IMedicineRepository medicines, IAuthorizationService auth,
        IAuditService audit, ISettingsService settings, IClock clock)
    {
        _batches = batches;
        _medicines = medicines;
        _auth = auth;
        _audit = audit;
        _settings = settings;
        _clock = clock;
    }

    public Task<List<MedicineBatch>> GetBatchesAsync(BatchFilter filter)
    {
        _auth.Demand(Permission.ManageInventory);
        filter.ExpiryAlertDays = _settings.Current.ExpiryAlertDays;
        return _batches.GetAllAsync(filter);
    }

    public Task<List<Medicine>> GetMedicinesForSelectionAsync()
    {
        _auth.Demand(Permission.ManageInventory);
        return _medicines.GetAllAsync(new MedicineFilter { Status = "Active" });
    }

    public async Task<MedicineBatch> SaveBatchAsync(MedicineBatch batch, string? adjustmentReason)
    {
        _auth.Demand(Permission.ManageInventory);
        var isNew = batch.BatchId == 0;
        batch.BatchNumber = batch.BatchNumber?.Trim().ToUpperInvariant() ?? string.Empty;
        BatchValidator.Validate(batch, isNew, _clock.Today).ThrowIfInvalid();

        if (await _batches.BatchNumberExistsAsync(batch.MedicineId, batch.BatchNumber, isNew ? null : batch.BatchId))
            throw new ValidationFailedException(new Dictionary<string, string>
            {
                [nameof(MedicineBatch.BatchNumber)] = "This batch number already exists for the selected medicine."
            });

        if (isNew)
        {
            batch.BatchId = await _batches.AddAsync(batch);
            await _audit.LogAsync("Create", "Batch", batch.BatchId.ToString(),
                $"Batch {batch.BatchNumber} added with {batch.AvailableQuantity} units (expiry {batch.ExpiryDate:yyyy-MM-dd})");
            return batch;
        }

        var existing = await _batches.GetByIdAsync(batch.BatchId)
                       ?? throw new BusinessRuleException("The batch no longer exists.");
        if (existing.MedicineId != batch.MedicineId)
            throw new BusinessRuleException("A batch cannot be moved to a different medicine.");

        var quantityChanged = existing.AvailableQuantity != batch.AvailableQuantity;
        if (quantityChanged && string.IsNullOrWhiteSpace(adjustmentReason))
            throw new ValidationFailedException(new Dictionary<string, string>
            {
                ["AdjustmentReason"] = "Enter a reason for the stock adjustment (e.g. damaged, stock count correction)."
            });

        await _batches.UpdateAsync(batch);
        await _audit.LogAsync(quantityChanged ? "StockAdjust" : "Update", "Batch", batch.BatchId.ToString(),
            quantityChanged
                ? $"Batch {batch.BatchNumber}: quantity {existing.AvailableQuantity} -> {batch.AvailableQuantity}. Reason: {adjustmentReason!.Trim()}"
                : $"Batch {batch.BatchNumber} details updated");
        return batch;
    }

    public Task<List<StockAlert>> GetLowStockAsync()
    {
        _auth.DemandAny(Permission.ManageInventory, Permission.ViewDashboard);
        return _batches.GetLowStockAsync();
    }

    public Task<List<MedicineBatch>> GetExpiryAlertsAsync(string mode)
    {
        _auth.DemandAny(Permission.ManageInventory, Permission.ViewDashboard);
        return _batches.GetExpiryAlertsAsync(_settings.Current.ExpiryAlertDays, mode);
    }

    public Task<StockSummary> GetStockSummaryAsync()
    {
        _auth.DemandAny(Permission.ManageInventory, Permission.ViewDashboard);
        return _batches.GetStockSummaryAsync();
    }
}
