using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;
using Microsoft.Extensions.Logging;

namespace MediCarePharmacy.Business.Services;

/// <summary>Writes audit records. Failures are logged but never break the user's operation.</summary>
public sealed class AuditService : IAuditService
{
    private readonly IAuditRepository _repository;
    private readonly ISessionService _session;
    private readonly ILogger<AuditService> _logger;

    public AuditService(IAuditRepository repository, ISessionService session, ILogger<AuditService> logger)
    {
        _repository = repository;
        _session = session;
        _logger = logger;
    }

    public async Task LogAsync(string action, string entity, string? entityId, string? details)
    {
        try
        {
            var userId = _session.CurrentUserId;
            if (userId == 0 && int.TryParse(entityId, out var id) && entity == "User") userId = id;
            await _repository.AddAsync(new AuditLog
            {
                UserId = userId == 0 ? null : userId,
                Action = action,
                EntityName = entity,
                EntityId = entityId,
                Details = details
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not write audit log {Action} {Entity} {EntityId}", action, entity, entityId);
        }
    }
}
