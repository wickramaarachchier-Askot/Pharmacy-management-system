using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Security;
using MediCarePharmacy.Business.Validators;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;

namespace MediCarePharmacy.Business.Services;

/// <summary>User administration. Every method requires the ManageUsers permission (Administrators only).</summary>
public sealed class UserService : IUserService
{
    private readonly IUserRepository _repo;
    private readonly IPasswordHasher _hasher;
    private readonly IAuthorizationService _auth;
    private readonly ISessionService _session;
    private readonly IAuditService _audit;

    public UserService(IUserRepository repo, IPasswordHasher hasher, IAuthorizationService auth, ISessionService session, IAuditService audit)
    {
        _repo = repo;
        _hasher = hasher;
        _auth = auth;
        _session = session;
        _audit = audit;
    }

    public Task<List<User>> GetAllAsync(string? search = null)
    {
        _auth.Demand(Permission.ManageUsers);
        return _repo.GetAllAsync(search);
    }

    public Task<List<Role>> GetRolesAsync()
    {
        _auth.Demand(Permission.ManageUsers);
        return _repo.GetRolesAsync();
    }

    public async Task<User> CreateAsync(User user, string password, string confirmPassword)
    {
        _auth.Demand(Permission.ManageUsers);
        user.Phone = string.IsNullOrWhiteSpace(user.Phone) ? null : ValidationRules.NormalizePhone(user.Phone);
        var v = UserValidator.Validate(user);
        if (ValidationRules.CheckPasswordPolicy(password) is { } error) v.Add("Password", error);
        if (password != confirmPassword) v.Add("ConfirmPassword", "Passwords do not match.");
        v.ThrowIfInvalid();

        if (await _repo.UsernameExistsAsync(user.Username, null))
            throw new ValidationFailedException(new Dictionary<string, string> { [nameof(User.Username)] = "This username is already taken." });

        user.PasswordHash = _hasher.Hash(password);
        user.UserId = await _repo.AddAsync(user);
        user.PasswordHash = string.Empty;
        await _audit.LogAsync("Create", "User", user.UserId.ToString(), $"User {user.Username} created with role {(UserRole)user.RoleId}");
        return user;
    }

    public async Task UpdateAsync(User user)
    {
        _auth.Demand(Permission.ManageUsers);
        user.Phone = string.IsNullOrWhiteSpace(user.Phone) ? null : ValidationRules.NormalizePhone(user.Phone);
        UserValidator.Validate(user).ThrowIfInvalid();

        var existing = await _repo.GetByIdAsync(user.UserId) ?? throw new BusinessRuleException("The user no longer exists.");
        var losingAdmin = existing.Role == UserRole.Administrator && existing.IsActive
                          && (user.RoleId != (int)UserRole.Administrator || !user.IsActive);
        if (losingAdmin && await _repo.CountActiveAdministratorsAsync(user.UserId) == 0)
            throw new BusinessRuleException("At least one active Administrator account is required.");
        if (user.UserId == _session.CurrentUserId && !user.IsActive)
            throw new BusinessRuleException("You cannot deactivate your own account.");

        await _repo.UpdateAsync(user);
        await _audit.LogAsync("Update", "User", user.UserId.ToString(),
            existing.RoleId != user.RoleId ? $"Role changed {existing.Role} -> {(UserRole)user.RoleId}" : "User details updated");
    }

    public async Task SetActiveAsync(int userId, bool isActive)
    {
        _auth.Demand(Permission.ManageUsers);
        var user = await _repo.GetByIdAsync(userId) ?? throw new BusinessRuleException("The user no longer exists.");
        if (!isActive)
        {
            if (userId == _session.CurrentUserId)
                throw new BusinessRuleException("You cannot deactivate your own account.");
            if (user.Role == UserRole.Administrator && await _repo.CountActiveAdministratorsAsync(userId) == 0)
                throw new BusinessRuleException("At least one active Administrator account is required.");
        }
        await _repo.SetActiveAsync(userId, isActive);
        await _audit.LogAsync(isActive ? "Activate" : "Deactivate", "User", userId.ToString(), user.Username);
    }

    public async Task ResetPasswordAsync(int userId, string newPassword, string confirmPassword)
    {
        _auth.Demand(Permission.ManageUsers);
        var v = new ValidationResult();
        if (ValidationRules.CheckPasswordPolicy(newPassword) is { } error) v.Add("Password", error);
        if (newPassword != confirmPassword) v.Add("ConfirmPassword", "Passwords do not match.");
        v.ThrowIfInvalid();

        var user = await _repo.GetByIdAsync(userId) ?? throw new BusinessRuleException("The user no longer exists.");
        await _repo.UpdatePasswordAsync(userId, _hasher.Hash(newPassword));
        await _audit.LogAsync("ResetPassword", "User", userId.ToString(), $"Password reset for {user.Username}");
    }
}
