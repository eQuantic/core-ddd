using Microsoft.EntityFrameworkCore;

namespace eQuantic.Core.Readme.Tests;

/// <summary>The tables the snippets of the Entity Framework packages describe, read from the script that creates them.</summary>
[TestFixture]
public sealed class EntityFrameworkSnippetTests
{
    [Test]
    public void The_audit_conventions_require_the_creation_time() =>
        ScriptOf(KnownSnippet.AuditConventions).Should().MatchRegex(@"""CreatedAt"" timestamp with time zone NOT NULL");

    [Test]
    public void The_json_resource_seeds_the_table() =>
        ScriptOf(KnownSnippet.JsonSeed, ("SeedData/countries.json", """[{ "id": 1, "name": "Portugal" }]"""))
            .Should().MatchRegex(@"INSERT INTO ""Country"" .*\s*VALUES \(1, 'Portugal'\)");

    // .UseFullyQualifiedPrimaryKeys()            // Product.Id → product_id
    // .RemoveEntitySuffixFromTableName("Data")   // ProductData → "products"
    [Test]
    public void The_relational_conventions_name_the_table_and_its_key() =>
        ScriptOf(KnownSnippet.RelationalConventions).Should().Contain("CREATE TABLE products (").And.Contain("product_id uuid NOT NULL");

    // ProductData → products table: snake_case, product_id PK, created_at default = UTC now.
    [Test]
    public void The_PostgreSQL_conventions_name_every_column_and_default_the_creation_time() =>
        ScriptOf(KnownSnippet.PostgreSqlConventions).Should().Contain("CREATE TABLE products (")
            .And.Contain("product_id uuid NOT NULL")
            .And.Contain("name text NOT NULL")
            .And.MatchRegex(@"created_at timestamp with time zone NOT NULL DEFAULT \(.+\)")
            .And.MatchRegex(@"PRIMARY KEY \(product_id\)");

    private static string ScriptOf(KnownSnippet snippet, params (string Path, string Content)[] resources)
    {
        var assembly = SnippetCompiler.Load(SnippetCompiler.Compile([SnippetSource.FileOf(snippet)]), resources);
        var context = assembly.GetTypes().Single(type => type.IsAssignableTo(typeof(DbContext)));

        // Nothing connects: the script comes from the model alone.
        var options = new DbContextOptionsBuilder().UseNpgsql("Host=nowhere").Options;
        using var database = (DbContext)Activator.CreateInstance(context, options)!;
        return database.Database.GenerateCreateScript();
    }
}
