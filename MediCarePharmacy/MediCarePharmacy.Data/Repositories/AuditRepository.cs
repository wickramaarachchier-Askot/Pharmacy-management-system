using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;

namespace MediCarePharmacy.Data.Repositories;

public class AuditRepository : RepositoryBase, IAuditRepository
{
    public AuditRepository(IDbConnectionFactory factory) : base(factory) { }

    public Task AddAsync(AuditLog log)
        => ExecuteAsync("INSERT INTO dbo.AuditLogs (UserID, Action, EntityName, EntityID, Details) VALUES (@UserID, @Action, @Entity, @EntityID, @Details);",
            ("@UserID", log.UserId), ("@Action", log.Action), ("@Entity", log.EntityName), ("@EntityID", log.EntityId),
            ("@Details", log.Details is { Length: > 1000 } d ? d[..1000] : log.Details));
}
