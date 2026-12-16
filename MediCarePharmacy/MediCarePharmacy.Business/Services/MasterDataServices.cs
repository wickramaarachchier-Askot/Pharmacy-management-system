using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Validators;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;

namespace MediCarePharmacy.Business.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _repo;
    private readonly IMedicineRepository _medicines;
    private readonly IAuthorizationService _auth;
    private readonly IAuditService _audit;

    public CategoryService(ICategoryRepository repo, IMedicineRepository medicines, IAuthorizationService auth, IAuditService audit)
    {
        _repo = repo;
        _medicines = medicines;
        _auth = auth;
        _audit = audit;
    }

    public Task<List<Category>> GetAllAsync(string? search = null)
    {
        _auth.DemandAny(Permission.ManageCategories, Permission.ManageMedicines, Permission.ManageInventory);
        return _repo.GetAllAsync(search);
    }

    public async Task<Category> SaveAsync(Category category)
    {
        _auth.Demand(Permission.ManageCategories);
        CategoryValidator.Validate(category).ThrowIfInvalid();
        var isNew = category.CategoryId == 0;

        if (await _repo.NameExistsAsync(category.CategoryName, isNew ? null : category.CategoryId))
            throw new ValidationFailedException(new Dictionary<string, string> { [nameof(Category.CategoryName)] = "A category with this name already exists." });

        if (isNew)
            category.CategoryId = await _repo.AddAsync(category);
        else
            await _repo.UpdateAsync(category);

        await _audit.LogAsync(isNew ? "Create" : "Update", "Category", category.CategoryId.ToString(), category.CategoryName);
        return category;
    }

    public async Task DeleteAsync(int categoryId)
    {
        _auth.Demand(Permission.ManageCategories);
        if (await _repo.IsInUseAsync(categoryId))
            throw new BusinessRuleException("This category has medicines assigned to it and cannot be deleted. Move the medicines to another category first.");
        await _repo.DeleteAsync(categoryId);
        await _audit.LogAsync("Delete", "Category", categoryId.ToString(), null);
    }

    public Task<List<Medicine>> GetMedicinesAsync(int categoryId)
    {
        _auth.DemandAny(Permission.ManageCategories, Permission.ManageMedicines);
        return _medicines.GetByCategoryAsync(categoryId);
    }
}

public sealed class MedicineService : IMedicineService
{
    private readonly IMedicineRepository _repo;
    private readonly IAuthorizationService _auth;
    private readonly IAuditService _audit;

    public MedicineService(IMedicineRepository repo, IAuthorizationService auth, IAuditService audit)
    {
        _repo = repo;
        _auth = auth;
        _audit = audit;
    }

    public Task<List<Medicine>> GetAllAsync(MedicineFilter filter)
    {
        _auth.DemandAny(Permission.ManageMedicines, Permission.ManageInventory, Permission.ManagePurchases);
        return _repo.GetAllAsync(filter);
    }

    public Task<Medicine?> GetByIdAsync(int medicineId)
    {
        _auth.DemandAny(Permission.ManageMedicines, Permission.ManageInventory);
        return _repo.GetByIdAsync(medicineId);
    }

    public Task<List<string>> GetManufacturersAsync()
    {
        _auth.DemandAny(Permission.ManageMedicines, Permission.ManageInventory);
        return _repo.GetManufacturersAsync();
    }

    public Task<string> GetNextCodeAsync()
    {
        _auth.Demand(Permission.ManageMedicines);
        return _repo.GetNextCodeAsync();
    }

    public async Task<Medicine> SaveAsync(Medicine medicine)
    {
        _auth.Demand(Permission.ManageMedicines);
        medicine.MedicineCode = medicine.MedicineCode?.Trim().ToUpperInvariant() ?? string.Empty;
        MedicineValidator.Validate(medicine).ThrowIfInvalid();
        var isNew = medicine.MedicineId == 0;

        if (await _repo.CodeExistsAsync(medicine.MedicineCode, isNew ? null : medicine.MedicineId))
            throw new ValidationFailedException(new Dictionary<string, string>
            {
                [nameof(Medicine.MedicineCode)] = $"Medicine ID {medicine.MedicineCode} is already used by another medicine."
            });

        if (isNew)
            medicine.MedicineId = await _repo.AddAsync(medicine);
        else
            await _repo.UpdateAsync(medicine);

        await _audit.LogAsync(isNew ? "Create" : "Update", "Medicine", medicine.MedicineId.ToString(), $"{medicine.MedicineCode} {medicine.MedicineName}");
        return medicine;
    }

    public async Task DeleteAsync(int medicineId)
    {
        _auth.Demand(Permission.ManageMedicines);
        if (await _repo.HasTransactionsAsync(medicineId))
            throw new BusinessRuleException("This medicine has batches, purchases or sales on record and cannot be deleted. Set its status to Inactive instead.");
        await _repo.DeleteAsync(medicineId);
        await _audit.LogAsync("Delete", "Medicine", medicineId.ToString(), null);
    }
}

public sealed class SupplierService : ISupplierService
{
    private readonly ISupplierRepository _repo;
    private readonly IAuthorizationService _auth;
    private readonly IAuditService _audit;

    public SupplierService(ISupplierRepository repo, IAuthorizationService auth, IAuditService audit)
    {
        _repo = repo;
        _auth = auth;
        _audit = audit;
    }

    public Task<List<Supplier>> GetAllAsync(string? search = null, bool activeOnly = false)
    {
        _auth.DemandAny(Permission.ManageSuppliers, Permission.ManagePurchases, Permission.ManageInventory);
        return _repo.GetAllAsync(search, activeOnly);
    }

    public Task<string> GetNextCodeAsync()
    {
        _auth.Demand(Permission.ManageSuppliers);
        return _repo.GetNextCodeAsync();
    }

    public async Task<Supplier> SaveAsync(Supplier supplier)
    {
        _auth.Demand(Permission.ManageSuppliers);
        supplier.Phone = ValidationRules.NormalizePhone(supplier.Phone ?? string.Empty);
        SupplierValidator.Validate(supplier).ThrowIfInvalid();
        var isNew = supplier.SupplierId == 0;

        if (await _repo.NameExistsAsync(supplier.SupplierName, isNew ? null : supplier.SupplierId))
            throw new ValidationFailedException(new Dictionary<string, string> { [nameof(Supplier.SupplierName)] = "A supplier with this name already exists." });

        if (isNew)
        {
            supplier.SupplierCode = await _repo.GetNextCodeAsync();
            supplier.SupplierId = await _repo.AddAsync(supplier);
        }
        else
        {
            await _repo.UpdateAsync(supplier);
        }

        await _audit.LogAsync(isNew ? "Create" : "Update", "Supplier", supplier.SupplierId.ToString(), supplier.CompanyName);
        return supplier;
    }

    public async Task DeleteAsync(int supplierId)
    {
        _auth.Demand(Permission.ManageSuppliers);
        if (await _repo.IsInUseAsync(supplierId))
            throw new BusinessRuleException("This supplier has purchase orders or stock batches on record and cannot be deleted. Mark the supplier as inactive instead.");
        await _repo.DeleteAsync(supplierId);
        await _audit.LogAsync("Delete", "Supplier", supplierId.ToString(), null);
    }

    public Task<List<Purchase>> GetPurchaseHistoryAsync(int supplierId)
    {
        _auth.DemandAny(Permission.ManageSuppliers, Permission.ManagePurchases);
        return _repo.GetPurchaseHistoryAsync(supplierId);
    }
}

public sealed class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _repo;
    private readonly IAuthorizationService _auth;
    private readonly IAuditService _audit;

    public CustomerService(ICustomerRepository repo, IAuthorizationService auth, IAuditService audit)
    {
        _repo = repo;
        _auth = auth;
        _audit = audit;
    }

    public Task<List<Customer>> GetAllAsync(string? search = null)
    {
        _auth.DemandAny(Permission.ManageCustomers, Permission.ProcessSales);
        return _repo.GetAllAsync(search);
    }

    public Task<Customer?> GetByIdAsync(int customerId)
    {
        _auth.DemandAny(Permission.ManageCustomers, Permission.ProcessSales);
        return _repo.GetByIdAsync(customerId);
    }

    public Task<string> GetNextCodeAsync()
    {
        _auth.Demand(Permission.ManageCustomers);
        return _repo.GetNextCodeAsync();
    }

    public async Task<Customer> SaveAsync(Customer customer)
    {
        _auth.Demand(Permission.ManageCustomers);
        customer.Phone = ValidationRules.NormalizePhone(customer.Phone ?? string.Empty);
        CustomerValidator.Validate(customer).ThrowIfInvalid();
        var isNew = customer.CustomerId == 0;

        if (await _repo.PhoneExistsAsync(customer.Phone, isNew ? null : customer.CustomerId))
            throw new ValidationFailedException(new Dictionary<string, string> { [nameof(Customer.Phone)] = "Another customer is already registered with this phone number." });

        if (isNew)
        {
            customer.CustomerCode = await _repo.GetNextCodeAsync();
            customer.CustomerId = await _repo.AddAsync(customer);
        }
        else
        {
            await _repo.UpdateAsync(customer);
        }

        await _audit.LogAsync(isNew ? "Create" : "Update", "Customer", customer.CustomerId.ToString(), customer.CustomerName);
        return customer;
    }

    public Task<List<Sale>> GetPurchaseHistoryAsync(int customerId)
    {
        _auth.DemandAny(Permission.ManageCustomers, Permission.ProcessSales);
        return _repo.GetPurchaseHistoryAsync(customerId);
    }
}
