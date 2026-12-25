using Npgsql;
using Testcontainers.PostgreSql;

namespace eQuantic.Core.Readme.Tests.NativeEngine;

/// <summary>An empty PostgreSQL in a container of its own.</summary>
public sealed class PostgreSqlDatabase : IAsyncDisposable
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>Without Docker the calling tests are ignored, or fail where CORE_DDD_ENGINE_TESTS requires them.</summary>
    public static async Task<PostgreSqlDatabase> StartAsync()
    {
        PostgreSqlDatabase? database = null;
        try
        {
            // Inside the try, since it is the creation that throws when there is no Docker.
            database = new PostgreSqlDatabase();
            await database._container.StartAsync();
            return database;
        }
        catch (Exception exception)
        {
            var reason = $"PostgreSQL could not start in a container (Docker required): {exception.Message}";
            if (database is not null)
            {
                // It may exist by now, and nobody else holds it.
                try
                {
                    await database.DisposeAsync();
                }
                catch (Exception disposal)
                {
                    reason += $" Nor could it be removed: {disposal.Message}";
                }
            }

            if (Environment.GetEnvironmentVariable("CORE_DDD_ENGINE_TESTS") == "required")
            {
                Assert.Fail(reason);
            }

            Assert.Ignore(reason);
            throw;
        }
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(ConnectionString);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>The rows of a query, each with its columns as text.</summary>
    public async Task<IReadOnlyList<string>> RowsAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(ConnectionString);
        await using var command = source.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            rows.Add(string.Join('|', Enumerable.Range(0, reader.FieldCount).Select(column => reader.IsDBNull(column) ? "null" : reader.GetValue(column))));
        }

        return rows;
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
