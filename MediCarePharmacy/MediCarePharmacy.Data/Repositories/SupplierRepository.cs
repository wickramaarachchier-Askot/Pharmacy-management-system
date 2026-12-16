using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class SupplierRepository : RepositoryBase, ISupplierRepository
{
    private const string SelectSql = @"
SELECT SupplierID, SupplierCode, SupplierName, ContactPerson, Phone, Email, Address, CompanyName, IsActive, CreatedAt
FROM dbo.Suppliers";

    public SupplierRepository(IDbConnectionFactory factory) : base(factory) { }

    private static Supplier Map(SqlDataReader r) => new()
    {
        SupplierId = r.Int("SupplierID"),
        SupplierCode = r.Str("SupplierCode"),
        SupplierName = r.Str("SupplierName"),
        ContactPerson = r.Str("ContactPerson"),
        Phone = r.Str("Phone"),
        Email = r.StrN("Email"),
        Address = r.StrN("Address"),
        CompanyName = r.Str("CompanyName"),
        IsActive = r.Bool("IsActive"),
        CreatedAt = r.Date("CreatedAt")
    };

    public Task<List<Supplier>> GetAllAsync(string? search, bool activeOnly)
        => QueryAsync(SelectSql + @"
WHERE (@Search IS NULL OR SupplierName LIKE @Search OR CompanyName LIKE @Search OR ContactPerson LIKE @Search
       OR SupplierCode LIKE @Search OR Phone LIKE @Search OR Email LIKE @Search)
  AND (@ActiveOnly = 0 OR IsActive = 1)
ORDER BY CompanyName;", Map, ("@Search", SqlText.Like(search)), ("@ActiveOnly", activeOnly));

    public Task<Supplier?> GetByIdAsync(int supplierId)
        => QuerySingleAsync(SelectSql + " WHERE SupplierID = @ID;", Map, ("@ID", supplierId));

    public async Task<string> GetNextCodeAsync()
    {
        var next = await ScalarAsync<int>(
            "SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(SupplierCode, 5, 16) AS INT)), 0) + 1 FROM dbo.Suppliers WHERE SupplierCode LIKE 'SUP-%';");
        return $"SUP-{next:000}";
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeId)
        => await ScalarAsync<int>("SELECT COUNT(1) FROM dbo.Suppliers WHERE SupplierName = @Name AND (@ExcludeID IS NULL OR SupplierID <> @ExcludeID);",
            ("@Name", name.Trim()), ("@ExcludeID", excludeId)) > 0;

    public Task<int> AddAsync(Supplier s)
        => ScalarAsync<int>(@"
INSERT INTO dbo.Suppliers (SupplierCode, SupplierName, ContactPerson, Phone, Email, Address, CompanyName, IsActive)
OUTPUT INSERTED.SupplierID
VALUES (@Code, @Name, @Contact, @Phone, @Email, @Address, @Company, @IsActive);",
            ("@Code", s.SupplierCode), ("@Name", s.SupplierName.Trim()), ("@Contact", s.ContactPerson.Trim()), ("@Phone", s.Phone.Trim()),
            ("@Email", SqlText.NullIfEmpty(s.Email)), ("@Address", SqlText.NullIfEmpty(s.Address)), ("@Company", s.CompanyName.Trim()),
            ("@IsActive", s.IsActive));

    public Task UpdateAsync(Supplier s)
        => ExecuteAsync(@"
UPDATE dbo.Suppliers
SET SupplierName = @Name, ContactPerson = @Contact, Phone = @Phone, Email = @Email, Address = @Address,
    CompanyName = @Company, IsActive = @IsActive
WHERE SupplierID = @ID;",
            ("@Name", s.SupplierName.Trim()), ("@Contact", s.ContactPerson.Trim()), ("@Phone", s.Phone.Trim()),
            ("@Email", SqlText.NullIfEmpty(s.Email)), ("@Address", SqlText.NullIfEmpty(s.Address)), ("@Company", s.CompanyName.Trim()),
            ("@IsActive", s.IsActive), ("@ID", s.SupplierId));

    public async Task<bool> IsInUseAsync(int supplierId)
        => await ScalarAsync<int>(@"
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Purchases WHERE SupplierID = @ID)
              OR EXISTS (SELECT 1 FROM dbo.MedicineBatches WHERE SupplierID = @ID)
            THEN 1 ELSE 0 END;", ("@ID", supplierId)) == 1;

    public Task DeleteAsync(int supplierId)
        => ExecuteAsync("DELETE FROM dbo.Suppliers WHERE SupplierID = @ID;", ("@ID", supplierId));

    public Task<List<Purchase>> GetPurchaseHistoryAsync(int supplierId)
        => QueryAsync(@"
SELECT p.PurchaseID, p.PurchaseNumber, p.InvoiceNumber, p.PurchaseDate, p.TotalAmount, p.Status,
       (SELECT COUNT(*) FROM dbo.PurchaseDetails d WHERE d.PurchaseID = p.PurchaseID) AS ItemCount
FROM dbo.Purchases p
WHERE p.SupplierID = @ID
ORDER BY p.PurchaseDate DESC, p.PurchaseID DESC;",
            r => new Purchase
            {
                PurchaseId = r.Int("PurchaseID"),
                PurchaseNumber = r.Str("PurchaseNumber"),
                InvoiceNumber = r.Str("InvoiceNumber"),
                PurchaseDate = r.Date("PurchaseDate"),
                TotalAmount = r.Dec("TotalAmount"),
                Status = r.Str("Status"),
                ItemCount = r.Int("ItemCount"),
                SupplierId = supplierId
            }, ("@ID", supplierId));
}
