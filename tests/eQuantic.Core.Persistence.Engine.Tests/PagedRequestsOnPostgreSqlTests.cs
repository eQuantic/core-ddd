using eQuantic.Core.Application.Querying;
using eQuantic.Core.Data.Modeling;
using eQuantic.Core.Data.PostgreSql.Extensions;
using eQuantic.Core.Data.Repository;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Domain.Entities.Requests;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace eQuantic.Core.Persistence.Engine.Tests;

[Entity("carriers")]
public sealed class CarrierData : IEntity<int>
{
    [EntityKey, StoredAs("id")]
    public int Id { get; set; }

    [StoredAs("name")]
    public string Name { get; set; } = "";

    public int GetKey() => Id;
    public void SetKey(int key) => Id = key;
}

[Entity("shipments")]
public sealed class ShipmentData : IEntity<int>
{
    [EntityKey, StoredAs("id")]
    public int Id { get; set; }

    /// <summary>Named as the carrier's own column: a sort by the carrier's name must not read this one.</summary>
    [StoredAs("name")]
    public string Name { get; set; } = "";

    [StoredAs("carrier_id")]
    public int CarrierId { get; set; }

    public CarrierData? Carrier { get; set; }

    public List<StopData> Stops { get; set; } = [];

    public int GetKey() => Id;
    public void SetKey(int key) => Id = key;
}

/// <summary>A stop, soft-deleted: a read leaves out the ones with a <see cref="DeletedAt" />.</summary>
[Entity("stops")]
public sealed class StopData : IEntity<int>, IEntityTimeEnded
{
    [EntityKey, StoredAs("id")]
    public int Id { get; set; }

    [StoredAs("shipment_id")]
    public int ShipmentId { get; set; }

    [StoredAs("deleted_at")]
    public DateTime? DeletedAt { get; set; }

    public int GetKey() => Id;
    public void SetKey(int key) => Id = key;
}

/// <summary>
/// What a client writes in the address (<c>orderBy</c>, <c>includeFields</c>), read by the native engine on PostgreSQL.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class PagedRequestsOnPostgreSqlTests
{
    // The shipments' own names go the other way from their carriers', and stop 12 is deleted.
    private const string Rows = """
        CREATE TABLE carriers (id int PRIMARY KEY, name text NOT NULL);
        CREATE TABLE shipments (id int PRIMARY KEY, name text NOT NULL, carrier_id int NOT NULL REFERENCES carriers);
        CREATE TABLE stops (id int PRIMARY KEY, shipment_id int NOT NULL REFERENCES shipments, deleted_at timestamptz);
        INSERT INTO carriers VALUES (1, 'alpha'), (2, 'beta'), (3, 'gamma');
        INSERT INTO shipments VALUES (1, 'x', 3), (2, 'y', 2), (3, 'z', 1);
        INSERT INTO stops VALUES (11, 1, NULL), (12, 1, now()), (13, 2, NULL);
        """;

    private PostgreSqlContainer? _container;
    private ServiceProvider? _provider;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
        }
        catch (Exception exception) when (Environment.GetEnvironmentVariable("CORE_DDD_ENGINE_TESTS") != "required")
        {
            Assert.Ignore($"PostgreSQL could not start in a container (Docker required): {exception.Message}");
        }

        await using (var connection = new NpgsqlConnection(_container!.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(Rows, connection);
            await command.ExecuteNonQueryAsync();
        }

        var services = new ServiceCollection();
        services.AddPostgreSqlDatabase(_container.GetConnectionString(), model => model
            .Entity<CarrierData>(_ => { })
            .Entity<ShipmentData>(shipment => shipment.Collection(x => x.Stops, stop => stop.ShipmentId))
            .Entity<StopData>(_ => { }));
        services.AddPostgreSqlRepositories();
        _provider = services.BuildServiceProvider();
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }

        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private async Task<IReadOnlyList<ShipmentData>> ReadAsync(string orderBy, params string[] includeFields)
    {
        SortingCollection<ShipmentData>.TryParse(orderBy, null, out var sort).Should().BeTrue();
        var request = new PagedListRequest<ShipmentData>(1, 10, null, sort, includeFields);

        using var scope = _provider!.CreateScope();
        var shipments = scope.ServiceProvider.GetRequiredService<IAsyncRepository<ShipmentData, int>>();
        var page = await shipments.GetPagedAsync(request.ToPageRequest(), request.ToQueryOptions());
        return page.Items.ToList();
    }

    [TestCase("carrier.name", new[] { 3, 2, 1 })]
    [TestCase("carrier.name:desc", new[] { 1, 2, 3 })]
    [TestCase("name", new[] { 1, 2, 3 })]
    public async Task A_sort_by_a_reference_reads_the_column_of_the_reference(string orderBy, int[] expected) =>
        (await ReadAsync(orderBy)).Select(shipment => shipment.Id).Should().Equal(expected);

    [Test]
    public async Task An_included_field_leaves_out_what_was_deleted()
    {
        var shipments = await ReadAsync("id", nameof(ShipmentData.Stops), nameof(ShipmentData.Carrier));

        shipments.Select(shipment => shipment.Stops.Select(stop => stop.Id).ToArray())
            .Should().BeEquivalentTo(new int[][] { [11], [13], [] }, options => options.WithStrictOrdering());
        shipments.Select(shipment => shipment.Carrier!.Name).Should().Equal("gamma", "beta", "alpha");
    }
}
