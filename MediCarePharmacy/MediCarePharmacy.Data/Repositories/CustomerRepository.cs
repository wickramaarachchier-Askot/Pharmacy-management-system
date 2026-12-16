using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class CustomerRepository : RepositoryBase, ICustomerRepository
{
    private const string SelectSql = @"
SELECT c.CustomerID, c.CustomerCode, c.CustomerName, c.Phone, c.Email, c.Address, c.CreatedAt,
       (SELECT COUNT(*) FROM dbo.Sales s WHERE s.CustomerID = c.CustomerID AND s.Status = 'Completed') AS TotalVisits,
       (SELECT ISNULL(SUM(s.TotalAmount), 0) FROM dbo.Sales s WHERE s.CustomerID = c.CustomerID AND s.Status = 'Completed') AS TotalSpent
FROM dbo.Customers c";

    public CustomerRepository(IDbConnectionFactory factory) : base(factory) { }

    private static Customer Map(SqlDataReader r) => new()
    {
        CustomerId = r.Int("CustomerID"),
        CustomerCode = r.Str("CustomerCode"),
        CustomerName = r.Str("CustomerName"),
        Phone = r.Str("Phone"),
        Email = r.StrN("Email"),
        Address = r.StrN("Address"),
        CreatedAt = r.Date("CreatedAt"),
        TotalVisits = r.Int("TotalVisits"),
        TotalSpent = r.Dec("TotalSpent")
    };

    public Task<List<Customer>> GetAllAsync(string? search)
        => QueryAsync(SelectSql + @"
WHERE (@Search IS NULL OR c.CustomerName LIKE @Search OR c.Phone LIKE @Search OR c.Email LIKE @Search OR c.CustomerCode LIKE @Search)
ORDER BY c.CustomerName;", Map, ("@Search", SqlText.Like(search)));

    public Task<Customer?> GetByIdAsync(int customerId)
        => QuerySingleAsync(SelectSql + " WHERE c.CustomerID = @ID;", Map, ("@ID", customerId));

    public async Task<string> GetNextCodeAsync()
    {
        var next = await ScalarAsync<int>(
            "SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(CustomerCode, 5, 16) AS INT)), 0) + 1 FROM dbo.Customers WHERE CustomerCode LIKE 'CUS-%';");
        return $"CUS-{next:0000}";
    }

    public async Task<bool> PhoneExistsAsync(string phone, int? excludeId)
        => await ScalarAsync<int>("SELECT COUNT(1) FROM dbo.Customers WHERE Phone = @Phone AND (@ExcludeID IS NULL OR CustomerID <> @ExcludeID);",
            ("@Phone", phone.Trim()), ("@ExcludeID", excludeId)) > 0;

    public Task<int> AddAsync(Customer c)
        => ScalarAsync<int>(@"
INSERT INTO dbo.Customers (CustomerCode, CustomerName, Phone, Email, Address)
OUTPUT INSERTED.CustomerID
VALUES (@Code, @Name, @Phone, @Email, @Address);",
            ("@Code", c.CustomerCode), ("@Name", c.CustomerName.Trim()), ("@Phone", c.Phone.Trim()),
            ("@Email", SqlText.NullIfEmpty(c.Email)), ("@Address", SqlText.NullIfEmpty(c.Address)));

    public Task UpdateAsync(Customer c)
        => ExecuteAsync("UPDATE dbo.Customers SET CustomerName = @Name, Phone = @Phone, Email = @Email, Address = @Address WHERE CustomerID = @ID;",
            ("@Name", c.CustomerName.Trim()), ("@Phone", c.Phone.Trim()), ("@Email", SqlText.NullIfEmpty(c.Email)),
            ("@Address", SqlText.NullIfEmpty(c.Address)), ("@ID", c.CustomerId));

    public Task<List<Sale>> GetPurchaseHistoryAsync(int customerId)
        => QueryAsync(@"
SELECT s.SaleID, s.InvoiceNumber, s.SaleDate, s.SubTotal, s.DiscountAmount, s.TotalAmount, s.Status, u.FullName AS CashierName,
       ISNULL((SELECT TOP 1 PaymentMethod FROM dbo.Payments p WHERE p.SaleID = s.SaleID), '') AS PaymentMethod,
       (SELECT ISNULL(SUM(Quantity), 0) FROM dbo.SaleDetails d WHERE d.SaleID = s.SaleID) AS ItemCount
FROM dbo.Sales s
JOIN dbo.Users u ON u.UserID = s.UserID
WHERE s.CustomerID = @ID
ORDER BY s.SaleDate DESC;",
            r => new Sale
            {
                SaleId = r.Int("SaleID"),
                InvoiceNumber = r.Str("InvoiceNumber"),
                SaleDate = r.Date("SaleDate"),
                SubTotal = r.Dec("SubTotal"),
                DiscountAmount = r.Dec("DiscountAmount"),
                TotalAmount = r.Dec("TotalAmount"),
                Status = r.Str("Status"),
                CashierName = r.Str("CashierName"),
                PaymentMethod = r.Str("PaymentMethod"),
                ItemCount = r.Int("ItemCount"),
                CustomerId = customerId
            }, ("@ID", customerId));
}
