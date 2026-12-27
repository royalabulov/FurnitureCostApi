using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Testcontainers.PostgreSql;

namespace FurnitureCostApi.Tests;

/// <summary>Runs the API on its own database in a PostgreSQL container that all tests share.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly Lazy<Task<PostgreSqlContainer>> Postgres = new(async () =>
    {
        var container = new PostgreSqlBuilder("postgres:18-alpine").Build();
        await container.StartAsync();
        return container;
    });

    public string ConnectionString { get; private set; } = "";

    protected virtual int Workers => 2;

    protected virtual int Iterations => 100;

    public async Task InitializeAsync()
        => ConnectionString = new NpgsqlConnectionStringBuilder((await Postgres.Value).GetConnectionString())
        {
            Database = $"test_{Guid.NewGuid():N}"
        }.ConnectionString;

    async Task IAsyncLifetime.DisposeAsync() => await DisposeAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .UseEnvironment("Testing")
        .UseSetting("ConnectionStrings:Default", ConnectionString)
        .UseSetting("Planning:Workers", Workers.ToString())
        .UseSetting("Planning:Iterations", Iterations.ToString())
        .UseSetting("Planning:PollInterval", "00:00:00.050");
}

/// <summary>Plans stay in the queue until the test takes them.</summary>
public class IdleApiFactory : ApiFactory
{
    protected override int Workers => 0;
}

/// <summary>Has one worker, which never finishes a plan by itself.</summary>
public class EndlessApiFactory : ApiFactory
{
    protected override int Workers => 1;

    protected override int Iterations => int.MaxValue;
}
