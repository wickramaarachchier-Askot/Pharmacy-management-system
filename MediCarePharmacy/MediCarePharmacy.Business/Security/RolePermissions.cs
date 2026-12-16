using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Business.Security;

/// <summary>Central role → permission matrix (single source of truth for UI and business rules).</summary>
public static class RolePermissions
{
    private static readonly IReadOnlyDictionary<UserRole, HashSet<Permission>> Matrix = new Dictionary<UserRole, HashSet<Permission>>
    {
        [UserRole.Administrator] = Enum.GetValues<Permission>().ToHashSet(),

        [UserRole.Pharmacist] = new()
        {
            Permission.ViewDashboard,
            Permission.ManageMedicines,
            Permission.ManageCategories,
            Permission.ManageInventory,
            Permission.ManageSuppliers,
            Permission.ManagePurchases,
            Permission.ViewInventoryReports
        },

        [UserRole.Cashier] = new()
        {
            Permission.ViewDashboard,
            Permission.ProcessSales,
            Permission.ManageCustomers
        }
    };

    public static bool Has(UserRole role, Permission permission)
        => Matrix.TryGetValue(role, out var set) && set.Contains(permission);

    public static IReadOnlySet<Permission> For(UserRole role)
        => Matrix.TryGetValue(role, out var set) ? set : new HashSet<Permission>();
}
