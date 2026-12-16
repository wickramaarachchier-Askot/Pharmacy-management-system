using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Business.Interfaces;

/// <summary>Holds the signed-in user for the lifetime of the session.</summary>
public interface ISessionService
{
    User? CurrentUser { get; }
    bool IsAuthenticated { get; }
    int CurrentUserId { get; }
    UserRole? CurrentRole { get; }
    DateTime? LoginTime { get; }
    void Start(User user);
    void End();
    event EventHandler? SessionChanged;
}

/// <summary>Role-based authorization. Demand* methods throw UnauthorizedAccessException.</summary>
public interface IAuthorizationService
{
    bool HasPermission(Permission permission);
    bool HasAny(params Permission[] permissions);
    void Demand(Permission permission);
    void DemandAny(params Permission[] permissions);
}

public interface IAuthService
{
    Task<AuthResult> LoginAsync(string username, string password);
    Task LogoutAsync();
    Task ChangePasswordAsync(string currentPassword, string newPassword, string confirmPassword);
}

public interface IAuditService
{
    Task LogAsync(string action, string entity, string? entityId, string? details);
}

public interface ISettingsService
{
    PharmacySettings Current { get; }
    Task<PharmacySettings> LoadAsync();
    Task SaveAsync(PharmacySettings settings);
}

public interface ICategoryService
{
    Task<List<Category>> GetAllAsync(string? search = null);
    Task<Category> SaveAsync(Category category);
    Task DeleteAsync(int categoryId);
    Task<List<Medicine>> GetMedicinesAsync(int categoryId);
}

public interface IMedicineService
{
    Task<List<Medicine>> GetAllAsync(MedicineFilter filter);
    Task<Medicine?> GetByIdAsync(int medicineId);
    Task<List<string>> GetManufacturersAsync();
    Task<string> GetNextCodeAsync();
    Task<Medicine> SaveAsync(Medicine medicine);
    Task DeleteAsync(int medicineId);
}

public interface ISupplierService
{
    Task<List<Supplier>> GetAllAsync(string? search = null, bool activeOnly = false);
    Task<string> GetNextCodeAsync();
    Task<Supplier> SaveAsync(Supplier supplier);
    Task DeleteAsync(int supplierId);
    Task<List<Purchase>> GetPurchaseHistoryAsync(int supplierId);
}

public interface ICustomerService
{
    Task<List<Customer>> GetAllAsync(string? search = null);
    Task<Customer?> GetByIdAsync(int customerId);
    Task<string> GetNextCodeAsync();
    Task<Customer> SaveAsync(Customer customer);
    Task<List<Sale>> GetPurchaseHistoryAsync(int customerId);
}

public interface IInventoryService
{
    Task<List<MedicineBatch>> GetBatchesAsync(BatchFilter filter);
    Task<List<Medicine>> GetMedicinesForSelectionAsync();
    Task<MedicineBatch> SaveBatchAsync(MedicineBatch batch, string? adjustmentReason);
    Task<List<StockAlert>> GetLowStockAsync();
    Task<List<MedicineBatch>> GetExpiryAlertsAsync(string mode);
    Task<StockSummary> GetStockSummaryAsync();
}

public interface IPurchaseService
{
    Task<List<Purchase>> GetAllAsync(PurchaseFilter filter);
    Task<Purchase?> GetByIdAsync(int purchaseId);
    Task<List<Medicine>> GetMedicinesForPurchaseAsync();
    Task<Purchase> CreateAsync(Purchase purchase);
    Task ReceiveAsync(int purchaseId);
    Task CancelAsync(int purchaseId);
}

public interface ISalesService
{
    Task<List<Medicine>> SearchMedicinesAsync(string? search);
    Task<List<MedicineBatch>> GetSellableBatchesAsync(int medicineId);
    Task<List<BatchAllocation>> AllocateAsync(int medicineId, int quantity, IReadOnlyDictionary<int, int> alreadyInCart);
    Task<List<Customer>> SearchCustomersAsync(string? search);
    SaleTotals CalculateTotals(IEnumerable<SaleLineRequest> lines, decimal discountPercent);
    decimal GetMaxDiscountPercent();
    Task<Sale> CompleteSaleAsync(SaleRequest request);
    Task<Sale?> GetSaleAsync(int saleId);
}

public interface IDashboardService
{
    Task<DashboardSummary> GetSummaryAsync();
    Task<List<SalesPoint>> GetDailySalesAsync(int days);
    Task<List<SalesPoint>> GetMonthlySalesAsync(int months);
    Task<List<Sale>> GetRecentSalesAsync(int count);
    Task<List<StockAlert>> GetLowStockAsync();
    Task<List<MedicineBatch>> GetExpiryAlertsAsync();
    Task<StockSummary> GetStockSummaryAsync();
}

public interface IReportService
{
    IReadOnlyList<ReportType> GetAvailableReports();
    (DateTime From, DateTime To) ResolveRange(ReportType type, DateTime from, DateTime to);
    bool UsesDateRange(ReportType type);
    Task<ReportTable> GenerateAsync(ReportType type, DateTime from, DateTime to);
}

public interface IUserService
{
    Task<List<User>> GetAllAsync(string? search = null);
    Task<List<Role>> GetRolesAsync();
    Task<User> CreateAsync(User user, string password, string confirmPassword);
    Task UpdateAsync(User user);
    Task SetActiveAsync(int userId, bool isActive);
    Task ResetPasswordAsync(int userId, string newPassword, string confirmPassword);
}

public interface IPdfExportService
{
    void ExportReport(ReportTable report, string filePath);
    void ExportReceipt(Sale sale, string filePath);
}
