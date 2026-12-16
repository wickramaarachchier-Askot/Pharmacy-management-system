using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Security;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Business.Services;

public sealed class SessionService : ISessionService
{
    public User? CurrentUser { get; private set; }
    public bool IsAuthenticated => CurrentUser is not null;
    public int CurrentUserId => CurrentUser?.UserId ?? 0;
    public UserRole? CurrentRole => CurrentUser?.Role;
    public DateTime? LoginTime { get; private set; }

    public event EventHandler? SessionChanged;

    public void Start(User user)
    {
        user.PasswordHash = string.Empty; // never keep the hash in memory longer than needed
        CurrentUser = user;
        LoginTime = DateTime.Now;
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void End()
    {
        CurrentUser = null;
        LoginTime = null;
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}

public sealed class AuthorizationService : IAuthorizationService
{
    private readonly ISessionService _session;

    public AuthorizationService(ISessionService session) => _session = session;

    public bool HasPermission(Permission permission)
        => _session.CurrentUser is { IsActive: true } user && RolePermissions.Has(user.Role, permission);

    public bool HasAny(params Permission[] permissions) => permissions.Any(HasPermission);

    public void Demand(Permission permission)
    {
        if (!_session.IsAuthenticated)
            throw new UnauthorizedAccessException("Your session has ended. Please sign in again.");
        if (!HasPermission(permission))
            throw new UnauthorizedAccessException("You do not have permission to perform this action.");
    }

    public void DemandAny(params Permission[] permissions)
    {
        if (!_session.IsAuthenticated)
            throw new UnauthorizedAccessException("Your session has ended. Please sign in again.");
        if (!HasAny(permissions))
            throw new UnauthorizedAccessException("You do not have permission to perform this action.");
    }
}
