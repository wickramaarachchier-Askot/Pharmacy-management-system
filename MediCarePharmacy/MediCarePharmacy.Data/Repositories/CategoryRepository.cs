using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class CategoryRepository : RepositoryBase, ICategoryRepository
{
    private const string SelectSql = @"
SELECT c.CategoryID, c.CategoryName, c.Description, c.CreatedAt,
       (SELECT COUNT(*) FROM dbo.Medicines m WHERE m.CategoryID = c.CategoryID) AS MedicineCount
FROM dbo.Categories c";

    public CategoryRepository(IDbConnectionFactory factory) : base(factory) { }

    private static Category Map(SqlDataReader r) => new()
    {
        CategoryId = r.Int("CategoryID"),
        CategoryName = r.Str("CategoryName"),
        Description = r.StrN("Description"),
        CreatedAt = r.Date("CreatedAt"),
        MedicineCount = r.Int("MedicineCount")
    };

    public Task<List<Category>> GetAllAsync(string? search)
        => QueryAsync(SelectSql + " WHERE (@Search IS NULL OR c.CategoryName LIKE @Search OR c.Description LIKE @Search) ORDER BY c.CategoryName;",
            Map, ("@Search", SqlText.Like(search)));

    public Task<Category?> GetByIdAsync(int categoryId)
        => QuerySingleAsync(SelectSql + " WHERE c.CategoryID = @ID;", Map, ("@ID", categoryId));

    public async Task<bool> NameExistsAsync(string name, int? excludeId)
        => await ScalarAsync<int>("SELECT COUNT(1) FROM dbo.Categories WHERE CategoryName = @Name AND (@ExcludeID IS NULL OR CategoryID <> @ExcludeID);",
            ("@Name", name.Trim()), ("@ExcludeID", excludeId)) > 0;

    public Task<int> AddAsync(Category category)
        => ScalarAsync<int>("INSERT INTO dbo.Categories (CategoryName, Description) OUTPUT INSERTED.CategoryID VALUES (@Name, @Description);",
            ("@Name", category.CategoryName.Trim()), ("@Description", SqlText.NullIfEmpty(category.Description)));

    public Task UpdateAsync(Category category)
        => ExecuteAsync("UPDATE dbo.Categories SET CategoryName = @Name, Description = @Description WHERE CategoryID = @ID;",
            ("@Name", category.CategoryName.Trim()), ("@Description", SqlText.NullIfEmpty(category.Description)), ("@ID", category.CategoryId));

    public async Task<bool> IsInUseAsync(int categoryId)
        => await ScalarAsync<int>("SELECT COUNT(1) FROM dbo.Medicines WHERE CategoryID = @ID;", ("@ID", categoryId)) > 0;

    public Task DeleteAsync(int categoryId)
        => ExecuteAsync("DELETE FROM dbo.Categories WHERE CategoryID = @ID;", ("@ID", categoryId));
}
