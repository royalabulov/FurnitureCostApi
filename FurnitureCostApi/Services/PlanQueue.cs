using FurnitureCostApi.Data;
using FurnitureCostApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Options;

namespace FurnitureCostApi.Services;

/// <summary>
/// Hands out queued plans to workers. The queue is the Plans table itself, so no plan is lost when the API restarts
/// and several instances can share the work.
/// <para>
/// A worker only leases a plan. If it disappears, the lease runs out and another worker takes over. The methods that
/// change a claimed plan return false when it no longer belongs to the caller, because it was cancelled or taken over.
/// </para>
/// </summary>
public class PlanQueue(IDbContextFactory<AppDbContext> contexts, IOptions<PlanningOptions> options)
{
    /// <summary>Takes the oldest free plan, or returns null when there is none.</summary>
    public async Task<ProductionPlan?> ClaimAsync(CancellationToken cancellationToken)
    {
        var (lease, maxAttempts) = (options.Value.Lease, options.Value.MaxAttempts);
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);

        await db.Plans
            .Where(p => p.Status == PlanStatus.Running && p.LeaseUntilUtc < DateTime.UtcNow && p.Attempt >= maxAttempts)
            .ExecuteUpdateAsync(Finish(PlanStatus.Failed), cancellationToken);

        // SKIP LOCKED makes workers that ask at the same moment pass over each other's row instead of waiting for it.
        var claimed = await db.Plans.FromSql($"""
            UPDATE "Plans"
            SET "Status" = 'Running', "Attempt" = "Attempt" + 1, "LeaseUntilUtc" = now() + {lease}
            WHERE "Id" = (
                SELECT "Id" FROM "Plans"
                WHERE "Status" = 'Queued' OR ("Status" = 'Running' AND "LeaseUntilUtc" < now())
                ORDER BY "Id"
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING *
            """).AsNoTracking().ToListAsync(cancellationToken);
        return claimed.SingleOrDefault();
    }

    public Task<bool> ExtendLeaseAsync(ProductionPlan plan, CancellationToken cancellationToken)
    {
        var lease = options.Value.Lease;
        return UpdateAsync(plan, update => update.SetProperty(p => p.LeaseUntilUtc, _ => DateTime.UtcNow + lease), cancellationToken);
    }

    public Task<bool> CompleteAsync(ProductionPlan plan, PlanResult result, CancellationToken cancellationToken)
        => UpdateAsync(plan, update =>
        {
            Finish(PlanStatus.Completed)(update);
            update.SetProperty(p => p.Result, result);
        }, cancellationToken);

    public Task<bool> FailAsync(ProductionPlan plan, CancellationToken cancellationToken)
        => UpdateAsync(plan, Finish(PlanStatus.Failed), cancellationToken);

    /// <summary>Puts the plan back, so another worker can start it right away.</summary>
    public Task<bool> ReturnAsync(ProductionPlan plan, CancellationToken cancellationToken)
        => UpdateAsync(plan, update => update.SetProperty(p => p.Status, PlanStatus.Queued), cancellationToken);

    /// <summary>Returns false when the plan has already finished or does not exist.</summary>
    public async Task<bool> CancelAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        return await db.Plans
            .Where(p => p.Id == id && (p.Status == PlanStatus.Queued || p.Status == PlanStatus.Running))
            .ExecuteUpdateAsync(Finish(PlanStatus.Cancelled), cancellationToken) == 1;
    }

    private static Action<UpdateSettersBuilder<ProductionPlan>> Finish(PlanStatus status) => update => update
        .SetProperty(p => p.Status, status)
        .SetProperty(p => p.FinishedAtUtc, _ => DateTime.UtcNow);

    /// <summary>The check and the change are one statement, so nothing can come in between.</summary>
    private async Task<bool> UpdateAsync(
        ProductionPlan plan, Action<UpdateSettersBuilder<ProductionPlan>> change, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        return await db.Plans
            .Where(p => p.Id == plan.Id && p.Attempt == plan.Attempt && p.Status == PlanStatus.Running)
            .ExecuteUpdateAsync(change, cancellationToken) == 1;
    }
}
