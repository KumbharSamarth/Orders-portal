using Microsoft.EntityFrameworkCore;
using Orders.Api.Data;
using Testcontainers.PostgreSql;
using Xunit;

namespace Orders.Api.Tests.Integration;

// Starts one throwaway Postgres container for all tests in the collection
public class PostgresFixture : IAsyncLifetime
{
    public string ConnectionString => _pg.GetConnectionString();
    private ApiFactory? _api;
    public ApiFactory Api => _api ??= new ApiFactory(ConnectionString);
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder().WithImage("postgres:16").Build();

    public OrdersDbContext NewDb() =>
        new(new DbContextOptionsBuilder<OrdersDbContext>().UseNpgsql(_pg.GetConnectionString()).Options);

    public async Task InitializeAsync()
    {
        await _pg.StartAsync();
        await using var db = NewDb();
        await db.Database.EnsureCreatedAsync();   // builds tables from the model, including unique indexes
    }

    public async Task DisposeAsync()
    {
        _api?.Dispose();
        await _pg.DisposeAsync();
    }
}

[CollectionDefinition("pg")]
public class PgCollection : ICollectionFixture<PostgresFixture> { }