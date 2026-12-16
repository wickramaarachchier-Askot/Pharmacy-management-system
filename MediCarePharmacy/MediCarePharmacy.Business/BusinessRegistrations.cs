using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Security;
using MediCarePharmacy.Business.Services;

namespace MediCarePharmacy.Business;

/// <summary>Service registrations used by the composition root (App.xaml.cs). All services are stateless singletons
/// except the session, which holds the signed-in user.</summary>
public static class BusinessRegistrations
{
    public static IEnumerable<(Type Service, Type Implementation)> Services()
    {
        yield return (typeof(IPasswordHasher), typeof(Pbkdf2PasswordHasher));
        yield return (typeof(ISessionService), typeof(SessionService));
        yield return (typeof(IAuthorizationService), typeof(AuthorizationService));
        yield return (typeof(IAuditService), typeof(AuditService));
        yield return (typeof(IAuthService), typeof(AuthService));
        yield return (typeof(ISettingsService), typeof(SettingsService));
        yield return (typeof(ICategoryService), typeof(CategoryService));
        yield return (typeof(IMedicineService), typeof(MedicineService));
        yield return (typeof(ISupplierService), typeof(SupplierService));
        yield return (typeof(ICustomerService), typeof(CustomerService));
        yield return (typeof(IInventoryService), typeof(InventoryService));
        yield return (typeof(IPurchaseService), typeof(PurchaseService));
        yield return (typeof(ISalesService), typeof(SalesService));
        yield return (typeof(IDashboardService), typeof(DashboardService));
        yield return (typeof(IReportService), typeof(ReportService));
        yield return (typeof(IUserService), typeof(UserService));
        yield return (typeof(IPdfExportService), typeof(PdfExportService));
    }
}
