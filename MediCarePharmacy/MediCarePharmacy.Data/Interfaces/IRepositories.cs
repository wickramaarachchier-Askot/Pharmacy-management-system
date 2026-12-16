using System.Data;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Data.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username);
    Task<User?> GetByIdAsync(int userId);
    Task<List<User>> GetAllAsync(string? search);
    Task<List<Role>> GetRolesAsync();
    Task<bool> UsernameExistsAsync(string username, int? excludeUserId);
    Task<int> AddAsync(User user);
    Task UpdateAsync(User user);
    Task SetActiveAsync(int userId, bool isActive);
    Task UpdatePasswordAsync(int userId, string passwordHash);
    Task RecordLoginSuccessAsync(int userId);
    Task RecordLoginFailureAsync(int userId, int maxAttempts, int lockoutMinutes);
    Task<int> CountActiveAdministratorsAsync(int? excludeUserId);
}

public interface ICategoryRepository
{
    Task<List<Category>> GetAllAsync(string? search);
    Task<Category?> GetByIdAsync(int categoryId);
    Task<bool> NameExistsAsync(string name, int? excludeId);
    Task<int> AddAsync(Category category);
    Task UpdateAsync(Category category);
    Task<bool> IsInUseAsync(int categoryId);
    Task DeleteAsync(int categoryId);
}

public interface IMedicineRepository
{
    Task<List<Medicine>> GetAllAsync(MedicineFilter filter);
    Task<Medicine?> GetByIdAsync(int medicineId);
    Task<List<Medicine>> GetByCategoryAsync(int categoryId);
    Task<List<string>> GetManufacturersAsync();
    Task<string> GetNextCodeAsync();
    Task<bool> CodeExistsAsync(string code, int? excludeId);
    Task<int> AddAsync(Medicine medicine);
    Task UpdateAsync(Medicine medicine);
    Task<bool> HasTransactionsAsync(int medicineId);
    Task DeleteAsync(int medicineId);
    Task<List<Medicine>> SearchSellableAsync(string? search);
}

public interface ISupplierRepository
{
    Task<List<Supplier>> GetAllAsync(string? search, bool activeOnly);
    Task<Supplier?> GetByIdAsync(int supplierId);
    Task<string> GetNextCodeAsync();
    Task<bool> NameExistsAsync(string name, int? excludeId);
    Task<int> AddAsync(Supplier supplier);
    Task UpdateAsync(Supplier supplier);
    Task<bool> IsInUseAsync(int supplierId);
    Task DeleteAsync(int supplierId);
    Task<List<Purchase>> GetPurchaseHistoryAsync(int supplierId);
}

public interface ICustomerRepository
{
    Task<List<Customer>> GetAllAsync(string? search);
    Task<Customer?> GetByIdAsync(int customerId);
    Task<string> GetNextCodeAsync();
    Task<bool> PhoneExistsAsync(string phone, int? excludeId);
    Task<int> AddAsync(Customer customer);
    Task UpdateAsync(Customer customer);
    Task<List<Sale>> GetPurchaseHistoryAsync(int customerId);
}

public interface IBatchRepository
{
    Task<List<MedicineBatch>> GetAllAsync(BatchFilter filter);
    Task<MedicineBatch?> GetByIdAsync(int batchId);
    Task<List<MedicineBatch>> GetSellableBatchesAsync(int medicineId);
    Task<bool> BatchNumberExistsAsync(int medicineId, string batchNumber, int? excludeId);
    Task<int> AddAsync(MedicineBatch batch);
    Task UpdateAsync(MedicineBatch batch);
    Task<List<StockAlert>> GetLowStockAsync();
    Task<List<MedicineBatch>> GetExpiryAlertsAsync(int days, string mode);
    Task<StockSummary> GetStockSummaryAsync();
}

public interface IPurchaseRepository
{
    Task<List<Purchase>> GetAllAsync(PurchaseFilter filter);
    Task<Purchase?> GetByIdAsync(int purchaseId);
    Task<bool> InvoiceExistsAsync(int supplierId, string invoiceNumber);
    Task<Purchase> CreateAsync(Purchase purchase, int userId);
    Task ReceiveAsync(int purchaseId, int userId);
    Task CancelAsync(int purchaseId, int userId);
}

public interface ISaleRepository
{
    Task<SaleCreateResult> CreateSaleAsync(SaleCreateModel model);
    Task<Sale?> GetByIdAsync(int saleId);
    Task<List<Sale>> GetRecentAsync(int count);
}

public interface IDashboardRepository
{
    Task<DashboardSummary> GetSummaryAsync(int expiryAlertDays);
    Task<List<SalesPoint>> GetDailySalesAsync(DateTime from, DateTime to);
    Task<List<SalesPoint>> GetMonthlySalesAsync(DateTime from);
}

public interface IReportRepository
{
    Task<DataTable> GetReportDataAsync(ReportType type, DateTime from, DateTime to, int expiryAlertDays);
}

public interface ISettingsRepository
{
    Task<List<SystemSetting>> GetAllAsync();
    Task SaveAsync(IDictionary<string, string> values);
}

public interface IAuditRepository
{
    Task AddAsync(AuditLog log);
}
