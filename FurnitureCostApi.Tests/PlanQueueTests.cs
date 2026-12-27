using System.Net;
using FurnitureCostApi.Data;
using FurnitureCostApi.Models;
using FurnitureCostApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FurnitureCostApi.Tests;

/// <summary>Plays the part of the workers by hand, to test what happens between two of them.</summary>
public class PlanQueueTests(IdleApiFactory factory) : IClassFixture<IdleApiFactory>, IAsyncLifetime
{
    private static readonly PlanResult Result = new([], 0, [], 1, 2);

    private readonly HttpClient _client = factory.CreateClient();
    private readonly PlanQueue _queue = factory.Services.GetRequiredService<PlanQueue>();

    public Task InitializeAsync() => ChangePlansAsync(plans => plans.ExecuteDeleteAsync());

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Oldest_plan_is_taken_first_and_only_once()
    {
        var first = await SubmitAsync();
        var second = await SubmitAsync();

        Assert.Equal(first, (await ClaimAsync())?.Id);
        Assert.Equal(second, (await ClaimAsync())?.Id);
        Assert.Null(await ClaimAsync());
    }

    [Fact]
    public async Task Workers_that_ask_at_the_same_time_get_different_plans()
    {
        for (var i = 0; i < 10; i++)
            await SubmitAsync();

        var claimed = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => ClaimAsync()));

        Assert.Equal(10, claimed.OfType<ProductionPlan>().DistinctBy(plan => plan.Id).Count());
        Assert.Equal(10, claimed.Count(plan => plan is null));
    }

    [Fact]
    public async Task Plan_of_a_lost_worker_is_taken_over()
    {
        await SubmitAsync();
        var lost = (await ClaimAsync())!;
        await ExpireLeasesAsync();

        var takenOver = (await ClaimAsync())!;

        Assert.Equal(lost.Id, takenOver.Id);
        Assert.False(await _queue.ExtendLeaseAsync(lost, default));
        Assert.False(await _queue.CompleteAsync(lost, Result, default)); // too late, another worker has it now
        Assert.True(await _queue.CompleteAsync(takenOver, Result, default));
        Assert.Equal(PlanStatus.Completed, await StatusAsync(lost.Id));
    }

    [Fact]
    public async Task Extended_lease_keeps_the_plan()
    {
        await SubmitAsync();
        var plan = (await ClaimAsync())!;
        await ExpireLeasesAsync();

        Assert.True(await _queue.ExtendLeaseAsync(plan, default));
        Assert.Null(await ClaimAsync());
    }

    [Fact]
    public async Task Plan_that_keeps_losing_its_worker_fails()
    {
        var id = await SubmitAsync();
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            Assert.Equal(attempt, (await ClaimAsync())?.Attempt);
            await ExpireLeasesAsync();
        }

        Assert.Null(await ClaimAsync());
        Assert.Equal(PlanStatus.Failed, await StatusAsync(id));
    }

    [Fact]
    public async Task Returned_plan_waits_in_the_queue_again()
    {
        var id = await SubmitAsync();

        Assert.True(await _queue.ReturnAsync((await ClaimAsync())!, default));

        Assert.Equal(PlanStatus.Queued, await StatusAsync(id));
        Assert.Equal(id, (await ClaimAsync())?.Id);
    }

    [Fact]
    public async Task Queued_plan_can_be_cancelled_once()
    {
        var id = await SubmitAsync();

        Assert.Equal(HttpStatusCode.NoContent, await CancelAsync(id));
        Assert.Equal(HttpStatusCode.Conflict, await CancelAsync(id));
        Assert.Null(await ClaimAsync());
    }

    [Fact]
    public async Task Result_of_a_cancelled_plan_is_not_saved()
    {
        var id = await SubmitAsync();
        var plan = (await ClaimAsync())!;

        Assert.Equal(HttpStatusCode.NoContent, await CancelAsync(id));

        Assert.False(await _queue.CompleteAsync(plan, Result, default));
        Assert.Equal(PlanStatus.Cancelled, await StatusAsync(id));
    }

    private Task<ProductionPlan?> ClaimAsync() => _queue.ClaimAsync(default);

    private async Task<int> SubmitAsync()
        => int.Parse((await _client.SubmitAsync(await _client.BookshelfAsync())).ToString().Split('/')[^1]);

    private async Task<HttpStatusCode> CancelAsync(int id) => (await _client.PostAsync($"/api/plans/{id}/cancel", null)).StatusCode;

    private Task ExpireLeasesAsync() => ChangePlansAsync(plans => plans.ExecuteUpdateAsync(
        update => update.SetProperty(plan => plan.LeaseUntilUtc, DateTime.UtcNow.AddMinutes(-1))));

    private async Task<PlanStatus> StatusAsync(int id)
    {
        await using var db = await CreateContextAsync();
        return (await db.Plans.SingleAsync(plan => plan.Id == id)).Status;
    }

    private async Task ChangePlansAsync(Func<DbSet<ProductionPlan>, Task<int>> change)
    {
        await using var db = await CreateContextAsync();
        await change(db.Plans);
    }

    private Task<AppDbContext> CreateContextAsync()
        => factory.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
}
