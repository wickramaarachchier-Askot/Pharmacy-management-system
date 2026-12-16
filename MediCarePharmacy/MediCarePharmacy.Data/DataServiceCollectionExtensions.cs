using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Data.Repositories;

namespace MediCarePharmacy.Data;

/// <summary>Registration helper used by the composition root (App.xaml.cs).</summary>
public static class DataRegistrations
{
    public static IEnumerable<(Type Service, Type Implementation)> Repositories()
    {
        yield return (typeof(IUserRepository), typeof(UserRepository));
        yield return (typeof(ICategoryRepository), typeof(CategoryRepository));
        yield return (typeof(IMedicineRepository), typeof(MedicineRepository));
        yield return (typeof(ISupplierRepository), typeof(SupplierRepository));
        yield return (typeof(ICustomerRepository), typeof(CustomerRepository));
        yield return (typeof(IBatchRepository), typeof(BatchRepository));
        yield return (typeof(IPurchaseRepository), typeof(PurchaseRepository));
        yield return (typeof(ISaleRepository), typeof(SaleRepository));
        yield return (typeof(IDashboardRepository), typeof(DashboardRepository));
        yield return (typeof(IReportRepository), typeof(ReportRepository));
        yield return (typeof(ISettingsRepository), typeof(SettingsRepository));
        yield return (typeof(IAuditRepository), typeof(AuditRepository));
    }

    public static IDbConnectionFactory CreateConnectionFactory(string connectionString) => new SqlConnectionFactory(connectionString);
}
