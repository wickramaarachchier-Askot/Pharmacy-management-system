namespace MediCarePharmacy.Models.Enums;

/// <summary>User roles. Values match dbo.Roles.RoleID.</summary>
public enum UserRole
{
    Administrator = 1,
    Pharmacist = 2,
    Cashier = 3
}

/// <summary>Payment methods. Names match the CHECK constraint on dbo.Payments.PaymentMethod.</summary>
public enum PaymentMethod
{
    Cash,
    Card,
    BankTransfer,
    MobileWallet
}

public enum PurchaseStatus
{
    Pending,
    Received,
    Cancelled
}

/// <summary>Fine-grained permissions used for role-based access control.</summary>
public enum Permission
{
    ViewDashboard,
    ManageMedicines,
    ManageCategories,
    ManageInventory,
    ManageSuppliers,
    ManageCustomers,
    ManagePurchases,
    ProcessSales,
    ViewSalesReports,
    ViewInventoryReports,
    ManageUsers,
    ManageSettings,
    ViewAuditLogs
}

public enum ReportType
{
    DailySales,
    WeeklySales,
    MonthlySales,
    CustomSales,
    MedicineInventory,
    LowStock,
    ExpiredMedicines,
    ExpiringSoon,
    Purchases,
    Suppliers,
    Revenue,
    ProfitAndLoss,
    AuditLog
}

public enum ReportColumnKind
{
    Text,
    Integer,
    Money,
    Date,
    DateTime
}

public enum BatchStatusFilter
{
    All,
    InStock,
    LowStock,
    ExpiringSoon,
    Expired,
    OutOfStock
}
