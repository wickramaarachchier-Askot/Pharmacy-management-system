using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Security;
using MediCarePharmacy.Business.Services;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MediCarePharmacy.Tests;

public class AuthServiceTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();
    private readonly FakeUserRepository _users = new();
    private readonly SessionService _session = new();

    private AuthService CreateService() => new(_users, _hasher, _session, new NullAuditService(), NullLogger<AuthService>.Instance);

    private User AddUser(string username, string password, bool active = true) => _users.Add(new User
    {
        Username = username, FullName = username, PasswordHash = _hasher.Hash(password),
        RoleId = (int)UserRole.Cashier, RoleName = "Cashier", IsActive = active
    });

    [Fact]
    public async Task Login_ValidCredentials_StartsSession()
    {
        AddUser("cashier", "Cashier@123");
        var result = await CreateService().LoginAsync("cashier", "Cashier@123");
        Assert.True(result.Success);
        Assert.True(_session.IsAuthenticated);
        Assert.Equal(UserRole.Cashier, _session.CurrentRole);
    }

    [Fact]
    public async Task Login_WrongPassword_FailsWithoutRevealingDetails()
    {
        AddUser("cashier", "Cashier@123");
        var result = await CreateService().LoginAsync("cashier", "wrong");
        Assert.False(result.Success);
        Assert.StartsWith("Invalid username or password.", result.Message);
        Assert.False(_session.IsAuthenticated);
    }

    [Fact]
    public async Task Login_UnknownUser_Fails()
    {
        var result = await CreateService().LoginAsync("nobody", "Whatever1");
        Assert.False(result.Success);
        Assert.Equal("Invalid username or password.", result.Message);
    }

    [Fact]
    public async Task Login_DeactivatedUser_Fails()
    {
        AddUser("old", "Old@12345", active: false);
        var result = await CreateService().LoginAsync("old", "Old@12345");
        Assert.False(result.Success);
        Assert.Contains("deactivated", result.Message);
    }

    [Fact]
    public async Task Login_LocksAfterRepeatedFailures()
    {
        AddUser("cashier", "Cashier@123");
        var service = CreateService();
        for (var i = 0; i < AuthService.MaxFailedAttempts; i++)
            await service.LoginAsync("cashier", "bad");

        var result = await service.LoginAsync("cashier", "Cashier@123");
        Assert.False(result.Success);
        Assert.Contains("locked", result.Message);
    }

    private sealed class NullAuditService : IAuditService
    {
        public Task LogAsync(string action, string entity, string? entityId, string? details) => Task.CompletedTask;
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        private readonly List<User> _users = new();

        public User Add(User user)
        {
            user.UserId = _users.Count + 1;
            _users.Add(user);
            return user;
        }

        private User? Find(int id) => _users.FirstOrDefault(u => u.UserId == id);

        private static User Copy(User u) => new()
        {
            UserId = u.UserId, Username = u.Username, PasswordHash = u.PasswordHash, FullName = u.FullName, RoleId = u.RoleId,
            RoleName = u.RoleName, IsActive = u.IsActive, FailedLoginAttempts = u.FailedLoginAttempts, LockoutEnd = u.LockoutEnd
        };

        public Task<User?> GetByUsernameAsync(string username)
            => Task.FromResult(_users.FirstOrDefault(u => u.Username == username) is { } u ? Copy(u) : null);

        public Task<User?> GetByIdAsync(int userId) => Task.FromResult(Find(userId) is { } u ? Copy(u) : null);
        public Task<List<User>> GetAllAsync(string? search) => Task.FromResult(_users.Select(Copy).ToList());
        public Task<List<Role>> GetRolesAsync() => Task.FromResult(new List<Role>());
        public Task<bool> UsernameExistsAsync(string username, int? excludeUserId) => Task.FromResult(_users.Any(u => u.Username == username && u.UserId != excludeUserId));
        public Task<int> AddAsync(User user) => Task.FromResult(Add(user).UserId);
        public Task UpdateAsync(User user) => Task.CompletedTask;
        public Task SetActiveAsync(int userId, bool isActive) { Find(userId)!.IsActive = isActive; return Task.CompletedTask; }
        public Task UpdatePasswordAsync(int userId, string passwordHash) { Find(userId)!.PasswordHash = passwordHash; return Task.CompletedTask; }

        public Task RecordLoginSuccessAsync(int userId)
        {
            var u = Find(userId)!;
            u.FailedLoginAttempts = 0;
            u.LockoutEnd = null;
            return Task.CompletedTask;
        }

        public Task RecordLoginFailureAsync(int userId, int maxAttempts, int lockoutMinutes)
        {
            var u = Find(userId)!;
            u.FailedLoginAttempts++;
            if (u.FailedLoginAttempts >= maxAttempts) u.LockoutEnd = DateTime.Now.AddMinutes(lockoutMinutes);
            return Task.CompletedTask;
        }

        public Task<int> CountActiveAdministratorsAsync(int? excludeUserId)
            => Task.FromResult(_users.Count(u => u.RoleId == 1 && u.IsActive && u.UserId != excludeUserId));
    }
}
