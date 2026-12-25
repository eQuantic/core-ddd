using DotNet.Testcontainers.Containers;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Persistence.MySql.Extensions;
using eQuantic.Core.Persistence.PostgreSql.Extensions;
using eQuantic.Core.Persistence.SqlServer.Extensions;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.MariaDb;
using Testcontainers.MsSql;
using Testcontainers.MySql;
using Testcontainers.PostgreSql;

namespace eQuantic.Core.Persistence.Providers.Tests;

public sealed class ShipmentData : IEntityTimeMark
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed class ShipmentContext(DbContextOptions options, Action<ModelBuilder> conventions) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ShipmentData>();
        conventions(modelBuilder);
    }
}

/// <summary>What the conventions of a relational provider do on its server.</summary>
public abstract class RelationalConventionsTests<TContainer> : ServerFixture<TContainer>
    where TContainer : IContainer, IDatabaseContainer
{
    /// <summary>An insert that gives the customer alone, in the names the conventions give the table and the column.</summary>
    protected abstract string InsertCustomerAlone { get; }

    protected abstract void Use(DbContextOptionsBuilder options, string connectionString);

    protected abstract void Apply(ModelBuilder modelBuilder);

    [Test]
    public async Task The_schema_is_created_and_stamps_the_creation_in_utc()
    {
        await using (var context = NewContext())
        {
            await context.Database.EnsureCreatedAsync();
            context.Add(new ShipmentData { CustomerName = "from the context" });
            await context.SaveChangesAsync();
            await context.Database.ExecuteSqlRawAsync(InsertCustomerAlone);
        }

        await using var read = NewContext();
        var stored = await read.Set<ShipmentData>().OrderBy(shipment => shipment.Id).ToListAsync();
        stored.Select(shipment => shipment.CustomerName).Should().Equal("from the context", "from the server");
        stored.Should().AllSatisfy(shipment => shipment.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(5)));
    }

    private ShipmentContext NewContext()
    {
        var options = new DbContextOptionsBuilder().EnableServiceProviderCaching(false);
        Use(options, Container.GetConnectionString());
        return new ShipmentContext(options.Options, Apply);
    }
}

[TestFixture]
public sealed class MySqlConventionsTests : RelationalConventionsTests<MySqlContainer>
{
    protected override string InsertCustomerAlone => "INSERT INTO shipments (customer_name) VALUES ('from the server')";

    protected override MySqlContainer Build() => new MySqlBuilder("mysql:8.4").Build();

    protected override void Use(DbContextOptionsBuilder options, string connectionString) =>
        options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)).UseMySqlDataModelNamingConvention();

    protected override void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyMySqlDataModelConventions(options => options.RemoveEntitySuffixFromTableName());
}

[TestFixture]
public sealed class MariaDbConventionsTests : RelationalConventionsTests<MariaDbContainer>
{
    protected override string InsertCustomerAlone => "INSERT INTO shipments (customer_name) VALUES ('from the server')";

    protected override MariaDbContainer Build() => new MariaDbBuilder("mariadb:11.4").Build();

    protected override void Use(DbContextOptionsBuilder options, string connectionString) =>
        options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)).UseMySqlDataModelNamingConvention();

    protected override void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyMySqlDataModelConventions(options => options.RemoveEntitySuffixFromTableName());
}

[TestFixture]
public sealed class PostgreSqlConventionsTests : RelationalConventionsTests<PostgreSqlContainer>
{
    protected override string InsertCustomerAlone => "INSERT INTO shipments (customer_name) VALUES ('from the server')";

    protected override PostgreSqlContainer Build() => new PostgreSqlBuilder("postgres:17-alpine").Build();

    protected override void Use(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UsePostgreSqlDataModelNamingConvention();

    protected override void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyPostgreSqlDataModelConventions(options => options.RemoveEntitySuffixFromTableName());

    // The time zone of the session is what PostgreSQL reads a timestamp in on its way to a timestamp with time zone.
    [TestCase(null, "timestamp with time zone")]
    [TestCase("timestamp with time zone", "timestamp with time zone")]
    [TestCase("timestamp without time zone", "timestamp without time zone")]
    public async Task The_server_stamps_its_own_now_whatever_the_time_zone_of_the_session(string? configured, string created)
    {
        // A database of its own, which EnsureCreated creates, so that no other test has made the table already.
        var connection = new NpgsqlConnectionStringBuilder(Container.GetConnectionString())
        {
            Database = "zone_" + Guid.NewGuid().ToString("N"),
            Timezone = "America/Sao_Paulo",
        };
        var options = new DbContextOptionsBuilder().EnableServiceProviderCaching(false);
        Use(options, connection.ConnectionString);
        await using var context = new ShipmentContext(options.Options, modelBuilder =>
        {
            if (configured is not null)
            {
                modelBuilder.Entity<ShipmentData>().Property(shipment => shipment.CreatedAt).HasColumnType(configured);
            }

            Apply(modelBuilder);
        });
        await context.Database.EnsureCreatedAsync();

        // now() is the start of the transaction, so the row and the question get the same instant.
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync(InsertCustomerAlone);
        var stored = await context.Set<ShipmentData>().AsNoTracking().SingleAsync();

        (await ScalarAsync<string>(context, "SHOW timezone")).Should().Be("America/Sao_Paulo");
        (await ScalarAsync<string>(context, "SELECT pg_typeof(created_at)::text FROM shipments")).Should().Be(created);
        stored.CreatedAt.Should().Be(await ScalarAsync<DateTime>(context, "SELECT now()"));
    }

    private static async Task<T> ScalarAsync<T>(DbContext context, string sql)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return (T)(await command.ExecuteScalarAsync())!;
    }
}

[TestFixture]
public sealed class SqlServerConventionsTests : RelationalConventionsTests<MsSqlContainer>
{
    protected override string InsertCustomerAlone => "INSERT INTO Shipments (CustomerName) VALUES ('from the server')";

    protected override MsSqlContainer Build() => new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    // The container's own connection is to master, which Entity Framework takes for a database that already has its tables.
    protected override void Use(DbContextOptionsBuilder options, string connectionString) =>
        options.UseSqlServer(connectionString.Replace("Database=master", "Database=shipments"));

    protected override void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.ApplySqlServerDataModelConventions(options => options.RemoveEntitySuffixFromTableName());
}
