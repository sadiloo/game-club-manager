using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameClub.Server.Tests.Ux019aVoidAsyncSupport;

public enum Ux019aSaveChangesFaultMode
{
    None,
    InvoiceVoidAudit,
    CatalogStockUpdate,
}

public sealed class Ux019aSaveChangesFaultGate
{
    public Ux019aSaveChangesFaultMode Mode { get; set; }

    public int SaveAttempts { get; internal set; }
}

public sealed class Ux019aSaveChangesFaultInterceptor(Ux019aVoidAsyncWebApplicationFactory hostFactory) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var gate = hostFactory.SaveChangesFaultGate;
        if (gate is not null && gate.Mode != Ux019aSaveChangesFaultMode.None && eventData.Context is not null)
        {
            gate.SaveAttempts++;
            var tracker = eventData.Context.ChangeTracker;
            if (gate.Mode == Ux019aSaveChangesFaultMode.InvoiceVoidAudit
                && tracker.Entries<AuditLogEntry>()
                    .Any(e => e.State == EntityState.Added && e.Entity.Action == "invoice.void"))
            {
                throw new InvalidOperationException("test_injected_void_audit_save_failure");
            }

            if (gate.Mode == Ux019aSaveChangesFaultMode.CatalogStockUpdate
                && tracker.Entries<CatalogItemEntity>().Any(e => e.State == EntityState.Modified)
                && tracker.Entries<AuditLogEntry>()
                    .Any(e => e.State == EntityState.Added && e.Entity.Action == "invoice.void"))
            {
                throw new InvalidOperationException("test_injected_catalog_stock_save_failure");
            }
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
