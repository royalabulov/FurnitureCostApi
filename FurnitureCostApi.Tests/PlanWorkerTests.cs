using Npgsql;

namespace FurnitureCostApi.Tests;

public class PlanWorkerTests
{
    [Fact]
    public async Task Cancelling_a_running_plan_frees_the_worker()
    {
        await using var factory = await StartAsync();
        var client = factory.CreateClient();
        var request = await client.BookshelfAsync();
        var first = await client.SubmitAsync(request);
        var second = await client.SubmitAsync(request);
        await client.WaitForAsync(first, "Running");

        await client.PostAsync($"{first}/cancel", null);

        await client.WaitForAsync(second, "Running");
        await client.WaitForAsync(first, "Cancelled");
    }

    [Fact]
    public async Task Plan_goes_back_to_the_queue_when_the_server_stops()
    {
        var factory = await StartAsync();
        var client = factory.CreateClient();
        await client.WaitForAsync(await client.SubmitAsync(await client.BookshelfAsync()), "Running");

        await factory.DisposeAsync();

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        Assert.Equal("Queued", await new NpgsqlCommand("SELECT \"Status\" FROM \"Plans\"", connection).ExecuteScalarAsync());
    }

    private static async Task<EndlessApiFactory> StartAsync()
    {
        var factory = new EndlessApiFactory();
        await factory.InitializeAsync();
        return factory;
    }
}
