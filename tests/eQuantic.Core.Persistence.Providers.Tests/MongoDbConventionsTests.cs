using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Persistence.MongoDb.Extensions;
using eQuantic.Core.Persistence.MongoDb.Options;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.MongoDb;

namespace eQuantic.Core.Persistence.Providers.Tests;

public sealed class NoteData : IEntityTimeMark
{
    public int Id { get; set; }
    public string AuthorName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public PlaceData? Place { get; set; }
    public List<TagData> Tags { get; set; } = [];
}

public sealed class PlaceData
{
    public string CityName { get; set; } = "";
}

public sealed class TagData
{
    public int Id { get; set; }
    public string LabelText { get; set; } = "";
}

public sealed class SeatData
{
    public int RowNumber { get; set; }
    public int SeatNumber { get; set; }
    public string HolderName { get; set; } = "";
}

public sealed class NoteContext(DbContextOptions options, Action<MongoDbDataModelConventionOptions> casing) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NoteData>(note =>
        {
            note.OwnsOne(x => x.Place);
            note.OwnsMany(x => x.Tags);
        });
        modelBuilder.Entity<SeatData>().HasKey(seat => new { seat.RowNumber, seat.SeatNumber });
        modelBuilder.ApplyMongoDbDataModelConventions(options => casing(options.RemoveEntitySuffixFromCollectionName()));
    }
}

/// <summary>What the conventions of the MongoDB provider do on its server.</summary>
[TestFixture]
public sealed class MongoDbConventionsTests : ServerFixture<MongoDbContainer>
{
    private static readonly TestCaseData[] Casings =
    [
        Casing("snake_case", options => options.UseSnakeCase(), "notes", "author_name", "city_name", "label_text", "seats", "holder_name"),
        Casing("camelCase", options => options.UseCamelCase(), "notes", "authorName", "cityName", "labelText", "seats", "holderName"),
        Casing("PascalCase", options => options.UsePascalCase(), "Notes", "AuthorName", "CityName", "LabelText", "Seats", "HolderName"),
    ];

    protected override MongoDbContainer Build() => new MongoDbBuilder("mongo:7").WithReplicaSet("rs0").Build();

    [TestCaseSource(nameof(Casings))]
    public async Task An_entity_is_stored_in_the_casing_and_read_back(
        Action<MongoDbDataModelConventionOptions> casing, string notes, string author, string city, string label, string seats, string holder)
    {
        var client = new MongoClient(Container.GetConnectionString());
        var name = "db_" + Guid.NewGuid().ToString("N");
        NoteContext NewContext() =>
            new(new DbContextOptionsBuilder().EnableServiceProviderCaching(false).UseMongoDB(client, name).Options, casing);

        await using (var context = NewContext())
        {
            context.Add(new NoteData
            {
                Id = 7, AuthorName = "Ana", CreatedAt = DateTime.UtcNow, Place = new PlaceData { CityName = "Porto" },
                Tags = [new TagData { Id = 5, LabelText = "first" }, new TagData { Id = 6, LabelText = "second" }],
            });
            context.Add(new SeatData { RowNumber = 3, SeatNumber = 14, HolderName = "Rui" });
            await context.SaveChangesAsync();
        }

        await using var read = NewContext();
        var note = await read.Set<NoteData>().SingleAsync(x => x.Id == 7 && x.AuthorName == "Ana");
        note.Place!.CityName.Should().Be("Porto");
        note.Tags.Select(tag => (tag.Id, tag.LabelText)).Should().Equal((5, "first"), (6, "second"));
        (await read.Set<SeatData>().SingleAsync(seat => seat.RowNumber == 3 && seat.SeatNumber == 14)).HolderName.Should().Be("Rui");

        var stored = await client.GetDatabase(name).GetCollection<BsonDocument>(notes).Find("{}").SingleAsync();
        stored["_id"].Should().Be((BsonValue)7);
        stored[author].Should().Be((BsonValue)"Ana");
        stored["Place"][city].Should().Be((BsonValue)"Porto");
        stored["Tags"][0][label].Should().Be((BsonValue)"first");
        var seat = await client.GetDatabase(name).GetCollection<BsonDocument>(seats).Find("{}").SingleAsync();
        seat[holder].Should().Be((BsonValue)"Rui");
    }

    private static TestCaseData Casing(string name, Action<MongoDbDataModelConventionOptions> casing, params object[] names) =>
        new TestCaseData([casing, .. names]).SetArgDisplayNames(name);
}
