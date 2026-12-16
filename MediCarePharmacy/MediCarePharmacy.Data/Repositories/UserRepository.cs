using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class UserRepository : RepositoryBase, IUserRepository
{
    private const string SelectSql = @"
SELECT u.UserID, u.Username, u.PasswordHash, u.FullName, u.Email, u.Phone, u.RoleID, r.RoleName,
       u.IsActive, u.FailedLoginAttempts, u.LockoutEnd, u.LastLogin, u.CreatedAt
FROM dbo.Users u
JOIN dbo.Roles r ON r.RoleID = u.RoleID";

    public UserRepository(IDbConnectionFactory factory) : base(factory) { }

    private static User Map(SqlDataReader r) => new()
    {
        UserId = r.Int("UserID"),
        Username = r.Str("Username"),
        PasswordHash = r.Str("PasswordHash"),
        FullName = r.Str("FullName"),
        Email = r.StrN("Email"),
        Phone = r.StrN("Phone"),
        RoleId = r.Int("RoleID"),
        RoleName = r.Str("RoleName"),
        IsActive = r.Bool("IsActive"),
        FailedLoginAttempts = r.Int("FailedLoginAttempts"),
        LockoutEnd = r.DateN("LockoutEnd"),
        LastLogin = r.DateN("LastLogin"),
        CreatedAt = r.Date("CreatedAt")
    };

    public Task<User?> GetByUsernameAsync(string username)
        => QuerySingleAsync(SelectSql + " WHERE u.Username = @Username;", Map, ("@Username", username.Trim()));

    public Task<User?> GetByIdAsync(int userId)
        => QuerySingleAsync(SelectSql + " WHERE u.UserID = @UserID;", Map, ("@UserID", userId));

    public Task<List<User>> GetAllAsync(string? search)
        => QueryAsync(SelectSql + @"
WHERE (@Search IS NULL OR u.Username LIKE @Search OR u.FullName LIKE @Search OR u.Email LIKE @Search OR r.RoleName LIKE @Search)
ORDER BY u.FullName;", Map, ("@Search", SqlText.Like(search)));

    public Task<List<Role>> GetRolesAsync()
        => QueryAsync("SELECT RoleID, RoleName, Description FROM dbo.Roles ORDER BY RoleID;",
            r => new Role { RoleId = r.Int("RoleID"), RoleName = r.Str("RoleName"), Description = r.StrN("Description") });

    public async Task<bool> UsernameExistsAsync(string username, int? excludeUserId)
        => await ScalarAsync<int>("SELECT COUNT(1) FROM dbo.Users WHERE Username = @Username AND (@ExcludeID IS NULL OR UserID <> @ExcludeID);",
            ("@Username", username.Trim()), ("@ExcludeID", excludeUserId)) > 0;

    public Task<int> AddAsync(User user)
        => ScalarAsync<int>(@"
INSERT INTO dbo.Users (Username, PasswordHash, FullName, Email, Phone, RoleID, IsActive)
OUTPUT INSERTED.UserID
VALUES (@Username, @PasswordHash, @FullName, @Email, @Phone, @RoleID, @IsActive);",
            ("@Username", user.Username.Trim()), ("@PasswordHash", user.PasswordHash), ("@FullName", user.FullName.Trim()),
            ("@Email", SqlText.NullIfEmpty(user.Email)), ("@Phone", SqlText.NullIfEmpty(user.Phone)),
            ("@RoleID", user.RoleId), ("@IsActive", user.IsActive));

    public Task UpdateAsync(User user)
        => ExecuteAsync(@"
UPDATE dbo.Users SET FullName = @FullName, Email = @Email, Phone = @Phone, RoleID = @RoleID, IsActive = @IsActive
WHERE UserID = @UserID;",
            ("@FullName", user.FullName.Trim()), ("@Email", SqlText.NullIfEmpty(user.Email)), ("@Phone", SqlText.NullIfEmpty(user.Phone)),
            ("@RoleID", user.RoleId), ("@IsActive", user.IsActive), ("@UserID", user.UserId));

    public Task SetActiveAsync(int userId, bool isActive)
        => ExecuteAsync("UPDATE dbo.Users SET IsActive = @IsActive, FailedLoginAttempts = 0, LockoutEnd = NULL WHERE UserID = @UserID;",
            ("@IsActive", isActive), ("@UserID", userId));

    public Task UpdatePasswordAsync(int userId, string passwordHash)
        => ExecuteAsync("UPDATE dbo.Users SET PasswordHash = @Hash, FailedLoginAttempts = 0, LockoutEnd = NULL WHERE UserID = @UserID;",
            ("@Hash", passwordHash), ("@UserID", userId));

    public Task RecordLoginSuccessAsync(int userId)
        => ExecuteAsync("UPDATE dbo.Users SET LastLogin = SYSDATETIME(), FailedLoginAttempts = 0, LockoutEnd = NULL WHERE UserID = @UserID;",
            ("@UserID", userId));

    public Task RecordLoginFailureAsync(int userId, int maxAttempts, int lockoutMinutes)
        => ExecuteAsync(@"
UPDATE dbo.Users
SET FailedLoginAttempts = FailedLoginAttempts + 1,
    LockoutEnd = CASE WHEN FailedLoginAttempts + 1 >= @MaxAttempts THEN DATEADD(MINUTE, @Minutes, SYSDATETIME()) ELSE LockoutEnd END
WHERE UserID = @UserID;",
            ("@MaxAttempts", maxAttempts), ("@Minutes", lockoutMinutes), ("@UserID", userId));

    public Task<int> CountActiveAdministratorsAsync(int? excludeUserId)
        => ScalarAsync<int>("SELECT COUNT(1) FROM dbo.Users WHERE RoleID = @RoleID AND IsActive = 1 AND (@ExcludeID IS NULL OR UserID <> @ExcludeID);",
            ("@RoleID", (int)UserRole.Administrator), ("@ExcludeID", excludeUserId));
}
