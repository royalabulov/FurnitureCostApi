namespace FurnitureCostApi.Services;

public class PlanningOptions
{
    /// <summary>How many plans one instance of the API works on at the same time.</summary>
    public int Workers { get; set; } = 2;

    /// <summary>How many layouts are tried for every material.</summary>
    public int Iterations { get; set; } = 5_000;

    /// <summary>How often a free worker looks for a new plan, and a busy one checks whether its plan was cancelled.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>How long a plan stays with a worker that gives no sign of life.</summary>
    public TimeSpan Lease { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>A plan that was started this many times without finishing is marked as failed.</summary>
    public int MaxAttempts { get; set; } = 3;
}
