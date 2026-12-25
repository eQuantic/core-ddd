using System.Diagnostics.CodeAnalysis;
using eQuantic.Core.CQS.Abstractions.Outbox;
using eQuantic.Core.Data.PostgreSql.Extensions;
using eQuantic.Core.Data.Repository;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.DomainEvents;
using eQuantic.Core.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace eQuantic.Core.Readme.Tests.NativeEngine;

/// <summary>What the tests ask of the snippets, whose types exist only once they are compiled.</summary>
public interface ISeam
{
    void Register(IServiceCollection services, string connectionString, bool refuseWholeRowWrites);

    Task PlaceAsync(IServiceProvider scope, Guid id, string customer);

    Task ShipAsync(IServiceProvider scope, Guid id, Func<Task> betweenLoadAndSave);

    Task SaveWithoutLoadingAsync(IServiceProvider scope, Guid id);
}

/// <summary>The section "The domain-persistence seam", put together and run on PostgreSQL.</summary>
[TestFixture]
public sealed class SeamTests
{
    /// <summary>Calls the snippets, and does nothing they are there to show.</summary>
    [StringSyntax("C#")]
    private const string Adapter = """
        using eQuantic.Core.Persistence;
        using eQuantic.Core.Persistence.Repositories;
        using eQuantic.Core.Readme.Tests.NativeEngine;

        public sealed class Seam : ISeam
        {
            public void Register(IServiceCollection services, string connectionString, bool refuseWholeRowWrites)
            {
                SeamRegistration.Run(services);
                if (refuseWholeRowWrites) RefuseWholeRow.Run(services);
                AuditingUser.Run(services, connectionString);
                services.AddScoped<PlaceOrderHandler>();
            }

            public Task PlaceAsync(IServiceProvider scope, Guid id, string customer) =>
                scope.GetRequiredService<PlaceOrderHandler>().Handle(new PlaceOrder(id, customer));

            public Task ShipAsync(IServiceProvider scope, Guid id, Func<Task> betweenLoadAndSave) =>
                SaveOrder.Run(
                    new InterruptedRepository<Order, OrderData>(Orders(scope), betweenLoadAndSave),
                    scope.GetRequiredService<IDomainUnitOfWork>(),
                    id);

            public Task SaveWithoutLoadingAsync(IServiceProvider scope, Guid id) =>
                Orders(scope).ModifyAsync(Order.Restore(id, "initech", "placed"));

            private static IAggregateRepository<Order, OrderData, Guid> Orders(IServiceProvider scope) =>
                scope.GetRequiredService<IAggregateRepository<Order, OrderData, Guid>>();
        }
        """;

    private readonly Outbox _outbox = new();
    private PostgreSqlDatabase? _database;
    private ISeam _seam = null!;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        KnownSnippet[] snippets =
        [
            KnownSnippet.SeamRegistration, KnownSnippet.Order, KnownSnippet.OrderMappers, KnownSnippet.PlaceOrder,
            KnownSnippet.SaveOrder, KnownSnippet.RefuseWholeRow, KnownSnippet.AuditingUser,
        ];
        var assembly = SnippetCompiler.Load(SnippetCompiler.Compile(
            [.. snippets.Select(SnippetSource.FileOf), .. SnippetSource.FilesUsedBy(snippets), Adapter]));
        _seam = (ISeam)Activator.CreateInstance(assembly.GetType("Seam")!)!;

        _database = await PostgreSqlDatabase.StartAsync();
        await _database.ExecuteAsync(
            "CREATE TABLE orders (id uuid PRIMARY KEY, customer text, status text, created_at timestamptz, created_by_id text)");
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [SetUp]
    public void EmptyTheOutbox() => _outbox.Messages.Clear();

    [Test]
    public async Task The_handler_writes_the_order_its_audit_and_its_event()
    {
        await using var services = Services();
        var id = await PlaceAsync(services);

        (await RowAsync(id)).Should().Be($"acme|placed|{MyApplicationContext.UserId}|True");
        _outbox.Messages.Should().ContainSingle().Which.Should().StartWith("OrderPlaced");
    }

    [Test]
    public async Task A_save_writes_what_the_aggregate_changed_and_keeps_what_another_request_wrote()
    {
        await using var services = Services();
        var id = await PlaceAsync(services);
        _outbox.Messages.Clear();

        await using (var scope = services.CreateAsyncScope())
        {
            await _seam.ShipAsync(scope.ServiceProvider, id,
                betweenLoadAndSave: () => _database!.ExecuteAsync($"UPDATE orders SET customer = 'globex' WHERE id = '{id}'"));
        }

        (await RowAsync(id)).Should().Be($"globex|shipped|{MyApplicationContext.UserId}|True");
        _outbox.Messages.Should().BeEmpty("loading an order places nothing");
    }

    [Test]
    public async Task An_order_nobody_loaded_is_written_whole_unless_that_is_refused()
    {
        await using var services = Services();
        await using var refusing = Services(refuseWholeRowWrites: true);
        var id = await PlaceAsync(services);
        await using var scope = services.CreateAsyncScope();
        await using var refusingScope = refusing.CreateAsyncScope();

        var accepted = () => _seam.SaveWithoutLoadingAsync(scope.ServiceProvider, id);
        var refused = () => _seam.SaveWithoutLoadingAsync(refusingScope.ServiceProvider, id);

        await accepted.Should().NotThrowAsync();
        await refused.Should().ThrowAsync<InvalidOperationException>();
    }

    private ServiceProvider Services(bool refuseWholeRowWrites = false)
    {
        var services = new ServiceCollection();
        _seam.Register(services, _database!.ConnectionString, refuseWholeRowWrites);

        // "+ the native provider repositories for your DataModels, and IOutboxRepository"
        services.AddPostgreSqlRepositories();
        services.AddSingleton<IOutboxRepository>(_outbox);
        return services.BuildServiceProvider();
    }

    private async Task<Guid> PlaceAsync(ServiceProvider services)
    {
        var id = Guid.NewGuid();
        await using var scope = services.CreateAsyncScope();
        await _seam.PlaceAsync(scope.ServiceProvider, id, "acme");
        return id;
    }

    /// <summary>Customer, status, who placed it, and whether that was a moment ago.</summary>
    private async Task<string> RowAsync(Guid id) => (await _database!.RowsAsync(
        $"SELECT customer, status, created_by_id, abs(extract(epoch FROM now() - created_at)) < 60 FROM orders WHERE id = '{id}'")).Single();

    private sealed class Outbox : IOutboxRepository
    {
        /// <summary>The type of each message staged.</summary>
        public List<string> Messages { get; } = [];

        public Task Add(IOutboxMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message.MessageType);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<IOutboxMessage>> GetPending(int batchSize = 100, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task MarkProcessed(Guid messageId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task MarkFailed(Guid messageId, string error, int maxAttempts, TimeSpan backoff, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task CleanupProcessed(TimeSpan olderThan, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}

/// <summary>A repository on which something else happens right after a load, as it does when two requests race.</summary>
public sealed class InterruptedRepository<TAggregate, TData>(IAggregateRepository<TAggregate, TData, Guid> inner, Func<Task> afterLoad)
    : IAggregateRepository<TAggregate, TData, Guid>
    where TAggregate : class, IDomainEntity<Guid>, IAggregateRoot
    where TData : class, IEntity<Guid>
{
    public async Task<TAggregate?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var aggregate = await inner.GetAsync(id, cancellationToken);
        await afterLoad();
        return aggregate;
    }

    public Task AddAsync(TAggregate aggregate, CancellationToken cancellationToken = default) => inner.AddAsync(aggregate, cancellationToken);

    public Task ModifyAsync(TAggregate aggregate, CancellationToken cancellationToken = default) => inner.ModifyAsync(aggregate, cancellationToken);

    public Task RemoveAsync(TAggregate aggregate, CancellationToken cancellationToken = default) => inner.RemoveAsync(aggregate, cancellationToken);
}
