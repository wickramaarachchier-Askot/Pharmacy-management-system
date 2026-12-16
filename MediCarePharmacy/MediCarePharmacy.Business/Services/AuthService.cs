using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Security;
using MediCarePharmacy.Business.Validators;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Exceptions;
using Microsoft.Extensions.Logging;

namespace MediCarePharmacy.Business.Services;

public sealed class AuthService : IAuthService
{
    public const int MaxFailedAttempts = 5;
    public const int LockoutMinutes = 15;
    private const string InvalidCredentials = "Invalid username or password.";

    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly ISessionService _session;
    private readonly IAuditService _audit;
    private readonly ILogger<AuthService> _logger;

    public AuthService(IUserRepository users, IPasswordHasher hasher, ISessionService session, IAuditService audit, ILogger<AuthService> logger)
    {
        _users = users;
        _hasher = hasher;
        _session = session;
        _audit = audit;
        _logger = logger;
    }

    public async Task<AuthResult> LoginAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return AuthResult.Fail("Please enter your username and password.");

        var user = await _users.GetByUsernameAsync(username.Trim());
        if (user is null)
        {
            // Hash anyway so response time does not reveal whether the username exists.
            _hasher.Verify(password, "PBKDF2-SHA256$100000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=");
            _logger.LogWarning("Failed login for unknown username {Username}", username.Trim());
            return AuthResult.Fail(InvalidCredentials);
        }

        if (user.LockoutEnd is { } lockoutEnd && lockoutEnd > DateTime.Now)
            return AuthResult.Fail($"Account temporarily locked after {MaxFailedAttempts} failed attempts. Try again after {lockoutEnd:HH:mm}.");

        if (!_hasher.Verify(password, user.PasswordHash))
        {
            await _users.RecordLoginFailureAsync(user.UserId, MaxFailedAttempts, LockoutMinutes);
            await _audit.LogAsync("LoginFailed", "User", user.UserId.ToString(), $"Failed login for {user.Username}");
            _logger.LogWarning("Failed login for user {UserId}", user.UserId);
            var remaining = MaxFailedAttempts - (user.FailedLoginAttempts + 1);
            return AuthResult.Fail(remaining > 0
                ? $"{InvalidCredentials} {remaining} attempt(s) remaining."
                : $"Account locked for {LockoutMinutes} minutes after too many failed attempts.");
        }

        if (!user.IsActive)
            return AuthResult.Fail("This account has been deactivated. Please contact the administrator.");

        await _users.RecordLoginSuccessAsync(user.UserId);
        _session.Start(user);
        await _audit.LogAsync("Login", "User", user.UserId.ToString(), $"{user.Username} signed in");
        _logger.LogInformation("User {UserId} signed in", user.UserId);
        return AuthResult.Ok(user);
    }

    public async Task LogoutAsync()
    {
        if (_session.CurrentUser is { } user)
        {
            await _audit.LogAsync("Logout", "User", user.UserId.ToString(), $"{user.Username} signed out");
            _logger.LogInformation("User {UserId} signed out", user.UserId);
        }
        _session.End();
    }

    public async Task ChangePasswordAsync(string currentPassword, string newPassword, string confirmPassword)
    {
        if (!_session.IsAuthenticated)
            throw new UnauthorizedAccessException("Please sign in again.");

        var v = new ValidationResult();
        if (string.IsNullOrEmpty(currentPassword)) v.Add("CurrentPassword", "Enter your current password.");
        if (ValidationRules.CheckPasswordPolicy(newPassword) is { } policyError) v.Add("NewPassword", policyError);
        if (newPassword != confirmPassword) v.Add("ConfirmPassword", "The new passwords do not match.");
        if (!string.IsNullOrEmpty(currentPassword) && currentPassword == newPassword) v.Add("NewPassword", "The new password must be different from the current password.");
        v.ThrowIfInvalid();

        var user = await _users.GetByIdAsync(_session.CurrentUserId)
                   ?? throw new BusinessRuleException("Your account could not be found.");
        if (!_hasher.Verify(currentPassword, user.PasswordHash))
            throw new ValidationFailedException(new Dictionary<string, string> { ["CurrentPassword"] = "The current password is incorrect." });

        await _users.UpdatePasswordAsync(user.UserId, _hasher.Hash(newPassword));
        await _audit.LogAsync("ChangePassword", "User", user.UserId.ToString(), "Password changed by user");
    }
}
