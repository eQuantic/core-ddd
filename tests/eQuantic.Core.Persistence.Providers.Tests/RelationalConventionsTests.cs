using DotNet.Testcontainers.Containers;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Persistence.MySql.Extensions;
using eQuantic.Core.Persistence.PostgreSql.Extensions;
using eQuantic.Core.Persistence.SqlServer.Extensions;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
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
