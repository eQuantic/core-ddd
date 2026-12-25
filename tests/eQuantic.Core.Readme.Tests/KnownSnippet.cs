namespace eQuantic.Core.Readme.Tests;

/// <summary>
/// A C# snippet of the README, and what the README leaves around it. A snippet that is not here fails
/// <see cref="ReadmeSnippetTests.Every_snippet_is_known"/>: add it, with the least that makes it compile.
/// </summary>
/// <param name="Name">What the tests call it.</param>
/// <param name="Marker">Text only this snippet has, which is how it is found wherever it moves to.</param>
/// <remarks>
/// The context writes every name in full, so that a <c>using</c> the snippet is missing stays missing. The types it
/// speaks of and the README does not show are in ReaderTypes.cs.
/// </remarks>
public sealed record KnownSnippet(string Name, string Marker)
{
    /// <summary>What comes between the snippet's own <c>using</c> lines and its code.</summary>
    public string Before { get; private init; } = "";

    /// <summary>What comes after its code.</summary>
    public string After { get; private init; } = "";

    /// <summary>The snippets the README tells the reader to have already.</summary>
    public IReadOnlyList<KnownSnippet> Uses { get; private init; } = [];

    /// <summary>The one type the snippet is read for by those that use it, when it is a program of its own.</summary>
    public string? OnlyType { get; private init; }

    /// <summary>Whether it needs a package that targets net10.0 alone.</summary>
    public bool NeedsNativeEngine { get; private init; }

    public bool Is(ReadmeBlock snippet) => snippet.Code.Contains(Marker, StringComparison.Ordinal);

    public override string ToString() => Name;

    // ---- names, in full --------------------------------------------------------------------------------------

    private const string Request = "global::eQuantic.Core.Domain.Entities.Requests.PagedListRequest";
    private const string Orders = "global::eQuantic.Core.Persistence.Repositories.IAggregateRepository<Order, OrderData, global::System.Guid>";
    private const string UnitOfWork = "global::eQuantic.Core.Persistence.IDomainUnitOfWork";
    private const string Services = "global::Microsoft.Extensions.DependencyInjection.IServiceCollection";
    private const string DbContext = "global::Microsoft.EntityFrameworkCore.DbContext";
    private const string DbContextOptions = "global::Microsoft.EntityFrameworkCore.DbContextOptions";
    private const string DbSet = "global::Microsoft.EntityFrameworkCore.DbSet";
    private const string ModelBuilder = "global::Microsoft.EntityFrameworkCore.ModelBuilder";

    // ---- eQuantic.Core.Domain --------------------------------------------------------------------------------

    public static readonly KnownSnippet EntityEquality = new("identity equality", "class Customer : EntityBase<Guid>");

    public static readonly KnownSnippet AggregateEvents = new("aggregate that raises an event", "class OrderPlaced(Guid orderId)")
    {
        OnlyType = "OrderPlaced",
    };

    public static readonly KnownSnippet ValueEquality = new("value equality", "class Money(decimal amount, string currency)");

    public static readonly KnownSnippet QueryString = new("predicate and sorts of a query string", "request.GetFilterPredicate()")
    {
        Before = $$"""
            public static class QueryString
            {
                public static (
                    global::System.Linq.Expressions.Expression<global::System.Func<Product, bool>>?,
                    global::System.Collections.Generic.IReadOnlyList<global::eQuantic.Linq.Web.QuerySort<Product>>) Run({{Request}}<Product> request)
                {
            """,
        After = "return (predicate, sorts); } }",
    };

    // ---- eQuantic.Core.Application ---------------------------------------------------------------------------

    public static readonly KnownSnippet QueryOptions = new("query options of a request", "= request.ToQueryOptions();")
    {
        Before = $$"""
            public static class RequestToQuery
            {
                public static async global::System.Threading.Tasks.Task Run(
                    {{Request}}<ProductData> request,
                    global::eQuantic.Core.Data.Repository.Read.IAsyncReadRepository<ProductData, global::System.Guid> readRepository)
                {
            """,
        After = "} }",
    };

    public static readonly KnownSnippet AllowedMethod = new("method a query string may call", "new QueryStringOptions().AllowMethods(")
    {
        Before = $$"""
            public static class AllowedMethod
            {
                public static global::eQuantic.Core.Data.Repository.Options.QueryOptions<ProductData> Run({{Request}}<ProductData> request)
                {
            """,
        After = "return options; } }",
    };

    // ---- eQuantic.Core.Exceptions ----------------------------------------------------------------------------

    public static readonly KnownSnippet ExceptionHandler = new("exception handler", "app.UseExceptionHandler(")
    {
        Before = "public static class Handler { public static void Run(global::Microsoft.AspNetCore.Builder.WebApplication app) {",
        After = "} }",
    };

    // ---- the Entity Framework packages -----------------------------------------------------------------------

    public static readonly KnownSnippet AuditConventions = new("audit conventions", "modelBuilder.ApplyDataModelConventions(")
    {
        Before = $$"""
            public sealed class AuditedContext({{DbContextOptions}} options) : {{DbContext}}(options)
            {
                public {{DbSet}}<ProductData> Products => Set<ProductData>();
            """,
        After = "}",
    };

    public static readonly KnownSnippet JsonSeed = new("seed from a JSON resource", ".HasJsonData<Country>(")
    {
        Before = $$"""
            public sealed class MyDbContext({{DbContextOptions}} options) : {{DbContext}}(options)
            {
                protected override void OnModelCreating({{ModelBuilder}} modelBuilder)
                {
            """,
        After = "} }",
    };

    public static readonly KnownSnippet RelationalConventions = new("relational conventions", "modelBuilder.ApplyRelationalDataModelConventions(")
    {
        Before = $$"""
            public sealed class RelationalContext({{DbContextOptions}} options) : {{DbContext}}(options)
            {
                public {{DbSet}}<ProductData> Products => Set<ProductData>();
                protected override void OnModelCreating({{ModelBuilder}} modelBuilder)
                {
            """,
        After = "} }",
    };

    public static readonly KnownSnippet PostgreSqlConventions = new("PostgreSQL conventions", "modelBuilder.ApplyPostgreSqlDataModelConventions(")
    {
        Before = $$"""
            public sealed class PostgreSqlContext({{DbContextOptions}} options) : {{DbContext}}(options)
            {
                public {{DbSet}}<ProductData> Products => Set<ProductData>();
            """,
        After = "}",
    };

    // ---- the seam --------------------------------------------------------------------------------------------

    public static readonly KnownSnippet SeamRegistration = new("registration of the seam", "services.AddDomainPersistence();")
    {
        Before = $"public static class SeamRegistration {{ public static void Run({Services} services) {{",
        After = "} }",
    };

    public static readonly KnownSnippet Order = new("order and its DataModel", "class OrderData : IEntity<Guid>, IEntityTimeMark")
    {
        Uses = [AggregateEvents],
    };

    public static readonly KnownSnippet OrderMappers = new("mappers of the order", "class OrderToData : IMapper<Order, OrderData>")
    {
        Uses = [Order],
    };

    public static readonly KnownSnippet PlaceOrder = new("handler that places an order", "class PlaceOrderHandler(")
    {
        Uses = [Order],
    };

    public static readonly KnownSnippet SaveOrder = new("save of a loaded order", "order!.Ship();")
    {
        Before = $$"""
            public static class SaveOrder
            {
                public static async global::System.Threading.Tasks.Task Run({{Orders}} orders, {{UnitOfWork}} unitOfWork, global::System.Guid id)
                {
            """,
        After = "} }",
        Uses = [Order],
    };

    public static readonly KnownSnippet RefuseWholeRow = new("refusal of whole-row writes", "options.RefuseWholeRowWrites = true")
    {
        Before = $"public static class RefuseWholeRow {{ public static void Run({Services} services) {{",
        After = "} }",
    };

    public static readonly KnownSnippet AuditingUser = new("auditing user", "new DataConventions().UseApplicationAudit()")
    {
        Before = $"public static class AuditingUser {{ public static void Run({Services} services, string connectionString) {{",
        After = "} }",
        Uses = [Order],
        NeedsNativeEngine = true,
    };

    /// <summary>In the section of the exceptions, about the order of the seam.</summary>
    public static readonly KnownSnippet ThrowNotFound = new("not found, thrown from a use case", "?? throw new EntityNotFoundException<Guid>(id)")
    {
        Before = $$"""
            public static class FindOrder
            {
                public static async global::System.Threading.Tasks.Task<Order> Run({{Orders}} orders, global::System.Guid id)
                {
            """,
        After = "return order; } }",
        Uses = [Order],
    };

    // ---- the walkthrough -------------------------------------------------------------------------------------

    public static readonly KnownSnippet Migration = new("migration of the walkthrough", "class CreateOrders : Migration")
    {
        Uses = [Order],
        NeedsNativeEngine = true,
    };

    public static readonly KnownSnippet CompositionRoot = new("composition root of the walkthrough", "WebApplication.CreateBuilder(args)")
    {
        Uses = [Order, OrderMappers, PlaceOrder, Migration],
        NeedsNativeEngine = true,
    };

    public static readonly KnownSnippet Endpoints = new("endpoints of the walkthrough", "app.MapPost(\"/v1/orders\"")
    {
        Before = "public static class Endpoints { public static void Run(global::Microsoft.AspNetCore.Builder.WebApplication app) {",
        After = "} }",
        Uses = [Order, PlaceOrder],
    };

    public static IReadOnlyList<KnownSnippet> All { get; } =
    [
        EntityEquality, AggregateEvents, ValueEquality, QueryString,
        QueryOptions, AllowedMethod,
        ExceptionHandler, ThrowNotFound,
        AuditConventions, JsonSeed, RelationalConventions, PostgreSqlConventions,
        SeamRegistration, Order, OrderMappers, PlaceOrder, SaveOrder, RefuseWholeRow, AuditingUser,
        Migration, CompositionRoot, Endpoints,
    ];

    /// <summary>What this target framework can compile: all of it on net10.0.</summary>
    public static IEnumerable<KnownSnippet> Compilable =>
#if NET10_0_OR_GREATER
        All;
#else
        All.Where(known => !known.NeedsNativeEngine);
#endif
}
