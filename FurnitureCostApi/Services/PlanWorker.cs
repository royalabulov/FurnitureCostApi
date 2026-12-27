using FurnitureCostApi.Models;
using FurnitureCostApi.Planning;
using Microsoft.Extensions.Options;

namespace FurnitureCostApi.Services;

/// <summary>Calculates queued plans in the background.</summary>
public class PlanWorker(PlanQueue queue, IOptions<PlanningOptions> options, ILogger<PlanWorker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(Enumerable.Range(0, options.Value.Workers).Select(_ => WorkAsync(stoppingToken)));

    private async Task WorkAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await queue.ClaimAsync(stoppingToken) is { } plan)
                    await CalculateAsync(plan, stoppingToken);
                else
                    await Task.Delay(options.Value.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // Most likely the database cannot be reached. The worker must survive that.
                logger.LogError(exception, "A planning worker had a problem and will try again.");
                await Task.Delay(options.Value.PollInterval, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private async Task CalculateAsync(ProductionPlan plan, CancellationToken stoppingToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var calculation = Task.Run(() => ProductionPlanner.Calculate(plan.Input, options.Value.Iterations, stop.Token), CancellationToken.None);

        try
        {
            await KeepLeaseAsync(plan, calculation, stop);
            await queue.CompleteAsync(plan, await calculation, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            await queue.ReturnAsync(plan, CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Stopped working on plan {PlanId}, because it was cancelled or taken over.", plan.Id);
        }
        catch (Exception exception) when (calculation.IsFaulted)
        {
            logger.LogError(exception, "Plan {PlanId} could not be calculated.", plan.Id);
            await queue.FailAsync(plan, stoppingToken);
        }
        finally
        {
            await stop.CancelAsync(); // also when the database failed, so that no calculation is left running
        }
    }

    /// <summary>Extends the lease until the calculation ends, and stops the calculation when the plan is no longer ours.</summary>
    private async Task KeepLeaseAsync(ProductionPlan plan, Task calculation, CancellationTokenSource stop)
    {
        while (await Task.WhenAny(calculation, Task.Delay(options.Value.PollInterval, stop.Token)) != calculation)
        {
            if (!stop.IsCancellationRequested && !await queue.ExtendLeaseAsync(plan, stop.Token))
                await stop.CancelAsync();
        }
    }
}
