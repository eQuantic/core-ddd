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

    [StoredAs("note")]
    public string? Note { get; set; }

    [StoredAs("weight")]
    public int? Weight { get; set; }

    [StoredAs("placed_at")]
    public DateTime PlacedAt { get; set; }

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
/// What a client writes in the address (<c>filterBy</c>, <c>orderBy</c>, <c>includeFields</c>), read by the native engine
/// on PostgreSQL.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class PagedRequestsOnPostgreSqlTests
{
    // The shipments' own names go the other way from their carriers', shipment 3 has no note and no weight, and stop 12
    // is deleted.
    private const string Rows = """
        CREATE TABLE carriers (id int PRIMARY KEY, name text NOT NULL);
        CREATE TABLE shipments (id int PRIMARY KEY, name text NOT NULL, carrier_id int NOT NULL REFERENCES carriers,
                                note text, weight int, placed_at timestamptz NOT NULL);
        CREATE TABLE stops (id int PRIMARY KEY, shipment_id int NOT NULL REFERENCES shipments, deleted_at timestamptz);
        INSERT INTO carriers VALUES (1, 'alpha'), (2, 'beta'), (3, 'gamma');
        INSERT INTO shipments VALUES (1, 'x', 3, 'fragile box', 5, '2026-03-01T00:00Z'),
                                     (2, 'y', 2, 'plain', 1, '2025-03-01T00:00Z'),
                                     (3, 'z', 1, NULL, NULL, '2026-05-01T00:00Z');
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

    private async Task<PagedResult<ShipmentData>> FilterAsync(string filterBy)
    {
        FilteringCollection<ShipmentData>.TryParse(filterBy, null, out var filter).Should().BeTrue();
        SortingCollection<ShipmentData>.TryParse("id", null, out var sort).Should().BeTrue();
        var request = new PagedListRequest<ShipmentData>(1, 10, filter, sort);

        using var scope = _provider!.CreateScope();
        var shipments = scope.ServiceProvider.GetRequiredService<IAsyncRepository<ShipmentData, int>>();
        return await shipments.GetPagedAsync(request.ToPageRequest(), request.ToQueryOptions());
    }

    [TestCase("note:nct(fragile)", new[] { 2, 3 })]
    [TestCase("note:nin(plain|other)", new[] { 1, 3 })]
    [TestCase("not(note:sw(fra))", new[] { 2, 3 })]
    [TestCase("not(and(weight:gt(3),carrierId:gt(0)))", new[] { 2, 3 })]
    [TestCase("not(or(weight:gt(3),note:eq(plain)))", new[] { 3 })]
    // The client that does not want those rows says so.
    [TestCase("note:nct(fragile),note:neq(null)", new[] { 2 })]
    public async Task A_negated_filter_keeps_the_rows_without_a_value(string filterBy, int[] expected)
    {
        var page = await FilterAsync(filterBy);

        page.Items.Select(shipment => shipment.Id).Should().Equal(expected);
        page.TotalCount.Should().Be(expected.Length);
    }

    // ToQueryOptions never allows client evaluation, so a filter the database could not run is refused, not read whole.
    [TestCase("note.length:gte(6)", new[] { 1 })]
    [TestCase("note.substring(0,3):eq(fra)", new[] { 1 })]
    [TestCase("placedAt.year:eq(2026)", new[] { 1, 3 })]
    [TestCase("weight.hasValue:eq(false)", new[] { 3 })]
    public async Task A_filter_that_computes_runs_in_the_database(string filterBy, int[] expected)
    {
        var page = await FilterAsync(filterBy);

        page.Items.Select(shipment => shipment.Id).Should().Equal(expected);
        page.TotalCount.Should().Be(expected.Length);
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
