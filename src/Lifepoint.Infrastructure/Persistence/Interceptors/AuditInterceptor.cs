using Lifepoint.Application.Abstractions;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Lifepoint.Infrastructure.Persistence.Interceptors;

/// <summary>Writes an <see cref="AuditEntry"/> in the same transaction as every change to an <see cref="IAuditable"/> entity.</summary>
public sealed class AuditInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddAuditEntries(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        AddAuditEntries(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void AddAuditEntries(DbContext? context)
    {
        if (context is null) return;

        var now = clock.GetUtcNow();
        var entries = context.ChangeTracker.Entries()
            .Where(e => e.Entity is IAuditable && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => new AuditEntry(
                currentUser.UserId,
                e.State switch
                {
                    EntityState.Added => AuditAction.Create,
                    EntityState.Deleted => AuditAction.Delete,
                    _ => AuditAction.Update,
                },
                e.Metadata.ClrType.Name,
                ((Entity)e.Entity).Id.ToString(),
                e.State == EntityState.Modified
                    ? string.Join(',', e.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name))
                    : null,
                now))
            .ToList();

        context.Set<AuditEntry>().AddRange(entries);
    }
}
