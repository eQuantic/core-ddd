using eQuantic.Core.DataModel;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Persistence.PostgreSql.Extensions;
using eQuantic.Core.Persistence.PostgreSql.Options;
using eQuantic.Core.Persistence.PostgreSql.Tests.TestEntities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace eQuantic.Core.Persistence.PostgreSql.Tests.Extensions;

[TestFixture]
public class ModelBuilderExtensionsTests
{
    private DbContextOptions<TestDbContext> _options;

    [SetUp]
    public void SetUp()
    {
        _options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_WithDefaultOptions_ShouldApplySnakeCaseConventions()
    {
        using var context = new TestDbContext(_options);
        var modelBuilder = new ModelBuilder();
        
        modelBuilder.Entity<ProductEntity>();
        
        modelBuilder.ApplyPostgreSqlDataModelConventions();

        var entityType = modelBuilder.Model.FindEntityType(typeof(ProductEntity));
        entityType.Should().NotBeNull();
        
        var tableName = entityType!.GetTableName();
        tableName.Should().Be("product_entities");
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_WithEntityTimeMark_ShouldSetDefaultValueForCreatedAt()
    {
        using var context = new TestDbContext(_options);
        var modelBuilder = new ModelBuilder();
        
        modelBuilder.Entity<ExampleEntity>();
        
        modelBuilder.ApplyPostgreSqlDataModelConventions();

        var entityType = modelBuilder.Model.FindEntityType(typeof(ExampleEntity));
        entityType.Should().NotBeNull();
        
        var createdAtProperty = entityType!.FindProperty(nameof(IEntityTimeMark.CreatedAt));
        createdAtProperty.Should().NotBeNull();
        createdAtProperty!.GetDefaultValueSql().Should().Be("NOW()");
    }

    [TestCase("timestamp with time zone", "NOW()")]
    [TestCase("timestamp(3) with time zone", "NOW()")]
    [TestCase("timestamptz", "NOW()")]
    [TestCase("TIMESTAMPTZ(3)", "NOW()")]
    [TestCase("timestamp without time zone", "NOW() AT TIME ZONE 'UTC'")]
    [TestCase("timestamp(3) without time zone", "NOW() AT TIME ZONE 'UTC'")]
    [TestCase("timestamp", "NOW() AT TIME ZONE 'UTC'")]
    public void ApplyPostgreSqlDataModelConventions_WithColumnType_ShouldSetTheDefaultValueOfThatType(string columnType, string expected)
    {
        var modelBuilder = new ModelBuilder();
        modelBuilder.Entity<ProductEntity>().Property(o => o.CreatedAt).HasColumnType(columnType);

        modelBuilder.ApplyPostgreSqlDataModelConventions();

        CreatedAtDefault(modelBuilder).Should().Be(expected);
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_WithColumnTypeFromConfigureConventions_ShouldSetTheDefaultValueOfThatType()
    {
        using var context = new TimestampWithoutTimeZoneDbContext(new DbContextOptionsBuilder()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options);

        var createdAt = context.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(ProductEntity))!.FindProperty(nameof(IEntityTimeMark.CreatedAt))!;

        createdAt.GetDefaultValueSql().Should().Be("NOW() AT TIME ZONE 'UTC'");
    }

    [Test]
    [NonParallelizable]
    public void ApplyPostgreSqlDataModelConventions_WithLegacyTimestampBehavior_ShouldSetTheDefaultValueOfTheTypeNpgsqlGivesTheColumn()
    {
        const string legacy = "Npgsql.EnableLegacyTimestampBehavior";
        AppContext.SetSwitch(legacy, true);
        try
        {
            var unspecified = new ModelBuilder();
            unspecified.Entity<ProductEntity>().Property(o => o.CreatedAt);
            unspecified.ApplyPostgreSqlDataModelConventions();
            CreatedAtDefault(unspecified).Should().Be("NOW() AT TIME ZONE 'UTC'");

            var withTimeZone = new ModelBuilder();
            withTimeZone.Entity<ProductEntity>().Property(o => o.CreatedAt).HasColumnType("timestamp with time zone");
            withTimeZone.ApplyPostgreSqlDataModelConventions();
            CreatedAtDefault(withTimeZone).Should().Be("NOW()");
        }
        finally
        {
            AppContext.SetSwitch(legacy, false);
        }
    }

    private static string? CreatedAtDefault(ModelBuilder modelBuilder) =>
        modelBuilder.Model.FindEntityType(typeof(ProductEntity))!
            .FindProperty(nameof(IEntityTimeMark.CreatedAt))!
            .GetDefaultValueSql();

    private sealed class TimestampWithoutTimeZoneDbContext(DbContextOptions options) : DbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ProductEntity>();
            modelBuilder.ApplyPostgreSqlDataModelConventions();
        }
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_WithoutEntityTimeMark_ShouldNotSetDefaultValue()
    {
        using var context = new TestDbContext(_options);
        var modelBuilder = new ModelBuilder();
        
        modelBuilder.Entity<SimpleEntity>();
        
        modelBuilder.ApplyPostgreSqlDataModelConventions();

        var entityType = modelBuilder.Model.FindEntityType(typeof(SimpleEntity));
        entityType.Should().NotBeNull();
        
        var properties = entityType!.GetProperties();
        properties.Should().NotContain(p => p.GetDefaultValueSql() != null);
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_WithEntityAuditingDisabled_ShouldNotSetDefaultValue()
    {
        using var context = new TestDbContext(_options);
        var modelBuilder = new ModelBuilder();
        
        modelBuilder.Entity<ExampleEntity>().Property(o => o.CreatedAt);
        
        modelBuilder.ApplyPostgreSqlDataModelConventions(options =>
        {
            options.EnableEntityAuditing(false);
        });

        var entityType = modelBuilder.Model.FindEntityType(typeof(ExampleEntity));
        entityType.Should().NotBeNull();
        
        var createdAtProperty = entityType!.FindProperty(nameof(IEntityTimeMark.CreatedAt));
        createdAtProperty.Should().NotBeNull();
        createdAtProperty!.GetDefaultValueSql().Should().BeNull();
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_WithUserRelationships_ShouldConfigureForeignKeysWithSnakeCase()
    {
        using var context = new TestDbContext(_options);
        var modelBuilder = new ModelBuilder();
        
        modelBuilder.Entity<ExampleEntity>().HasKey(o => o.Id);
        modelBuilder.Entity<TestUser>().HasKey(o => o.Id);
        
        modelBuilder.ApplyPostgreSqlDataModelConventions();

        var entityType = modelBuilder.Model.FindEntityType(typeof(ExampleEntity));
        entityType.Should().NotBeNull();
        
        var tableName = entityType!.GetTableName();
        tableName.Should().Be("example_entities");
        
        var foreignKeys = entityType!.GetForeignKeys();
        foreignKeys.Should().HaveCount(3);
        
        var createdByForeignKey = foreignKeys.FirstOrDefault(fk => 
            fk.Properties.Any(p => p.Name == nameof(ExampleEntity.CreatedById)));
        createdByForeignKey.Should().NotBeNull();
        createdByForeignKey!.IsRequired.Should().BeTrue();
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_WithFullyQualifiedPrimaryKeys_ShouldConfigurePrimaryKeyColumnNames()
    {
        using var context = new TestDbContext(_options);
        var modelBuilder = new ModelBuilder();
        
        modelBuilder.Entity<ProductEntity>().HasKey(o => o.Id);
        
        modelBuilder.ApplyPostgreSqlDataModelConventions(options =>
        {
            options.RemoveEntitySuffixFromTableName("Entity");
            options.UseFullyQualifiedPrimaryKeys();
        });

        var entityType = modelBuilder.Model.FindEntityType(typeof(ProductEntity));
        entityType.Should().NotBeNull();
        
        var tableName = entityType!.GetTableName();
        tableName.Should().Be("products");
        
        var idProperty = entityType!.FindProperty(nameof(ProductEntity.Id));
        idProperty.Should().NotBeNull();
        idProperty!.GetColumnName().Should().Be("product_id");
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_WithCustomOptions_ShouldApplyCustomConfiguration()
    {
        using var context = new TestDbContext(_options);
        var modelBuilder = new ModelBuilder();
        
        modelBuilder.Entity<ProductEntity>();
        
        modelBuilder.ApplyPostgreSqlDataModelConventions(options =>
        {
            options.RemoveEntitySuffixFromTableName("Entity");
            options.EnableEntityAuditing();
        });

        var entityType = modelBuilder.Model.FindEntityType(typeof(ProductEntity));
        entityType.Should().NotBeNull();
        
        var tableName = entityType!.GetTableName();
        tableName.Should().Be("products");
        
        var createdAtProperty = entityType!.FindProperty(nameof(IEntityTimeMark.CreatedAt));
        createdAtProperty.Should().NotBeNull();
        createdAtProperty!.GetDefaultValueSql().Should().Be("NOW()");
    }

    [Test]
    public void ApplyPostgreSqlDataModelConventions_MultipleEntitiesWithTimeMark_ShouldSetDefaultValueForAll()
    {
        using var context = new TestDbContext(_options);
        var modelBuilder = new ModelBuilder();
        
        modelBuilder.Entity<ExampleEntity>();
        modelBuilder.Entity<TestUser>();
        modelBuilder.Entity<ProductEntity>();
        
        modelBuilder.ApplyPostgreSqlDataModelConventions();

        var exampleEntityType = modelBuilder.Model.FindEntityType(typeof(ExampleEntity));
        var testUserEntityType = modelBuilder.Model.FindEntityType(typeof(TestUser));
        var productEntityType = modelBuilder.Model.FindEntityType(typeof(ProductEntity));
        
        exampleEntityType.Should().NotBeNull();
        testUserEntityType.Should().NotBeNull();
        productEntityType.Should().NotBeNull();
        
        var exampleCreatedAt = exampleEntityType!.FindProperty(nameof(IEntityTimeMark.CreatedAt));
        var userCreatedAt = testUserEntityType!.FindProperty(nameof(IEntityTimeMark.CreatedAt));
        var productCreatedAt = productEntityType!.FindProperty(nameof(IEntityTimeMark.CreatedAt));
        
        exampleCreatedAt!.GetDefaultValueSql().Should().Be("NOW()");
        userCreatedAt!.GetDefaultValueSql().Should().Be("NOW()");
        productCreatedAt!.GetDefaultValueSql().Should().Be("NOW()");
    }
}