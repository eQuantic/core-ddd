using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using eQuantic.Core.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace eQuantic.Core.Readme.Tests.NativeEngine;

/// <summary>
/// The section "End-to-end walkthrough", followed to the letter: its files, with the packages it installs, as one
/// program that serves HTTP over PostgreSQL.
/// </summary>
[TestFixture]
public sealed partial class WalkthroughTests
{
    /// <summary>
    /// Comes after the exception handler, where the README says to throw "anywhere": its own example of that behind a
    /// route, and what <see cref="Observe"/> adds.
    /// </summary>
    [StringSyntax("C#")]
    private const string Probe = """
        app.MapGet("/v1/orders/{id:guid}", async (Guid id, eQuantic.Core.Persistence.Repositories.IAggregateRepository<Order, OrderData, Guid> orders) =>
            Results.Ok(await FindOrder.Run(orders, id)));
        eQuantic.Core.Readme.Tests.NativeEngine.WalkthroughTests.Observe(app);
        """;

    /// <summary>Room for a cold start and the migration on a slow runner.</summary>
    private static readonly TimeSpan StartLimit = TimeSpan.FromSeconds(60);

    private static readonly Guid Acme = Guid.NewGuid();
    private static readonly Guid AcmeToo = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static TaskCompletionSource<WebApplication> _started = new();

    private PostgreSqlDatabase? _database;
    private WebApplication? _app;
#pragma warning disable NUnit1032 // Nothing to dispose: a task holds no resource here, and one that still runs refuses it.
    private Task? _running;
#pragma warning restore NUnit1032
    private HttpClient _http = null!;

    /// <summary>Called by the program itself, which nothing outside of it can reach.</summary>
    public static void Observe(WebApplication app)
    {
        app.MapGet("/fail/{exception}", (string exception) =>
        {
            throw exception switch
            {
                nameof(NoDataFoundException) => new NoDataFoundException(typeof(Product)),
                nameof(InvalidEntityReferenceException) => new InvalidEntityReferenceException<int>(1),
                nameof(InvalidEntityRequestException) => new InvalidEntityRequestException("refused"),
                nameof(ForbiddenAccessException) => new ForbiddenAccessException("refused"),
                nameof(DependencyNotFoundException) => new DependencyNotFoundException(typeof(Product)),
                _ => new InvalidOperationException("nobody expected this"),
            };
        });
        app.Lifetime.ApplicationStarted.Register(() => _started.TrySetResult(app));
    }

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        KnownSnippet[] files = [KnownSnippet.Order, KnownSnippet.OrderMappers, KnownSnippet.PlaceOrder, KnownSnippet.Migration, KnownSnippet.ThrowNotFound];
        var program = SnippetCompiler.Load(SnippetCompiler.Compile(
            [ProgramFile(), .. files.Select(SnippetSource.FileOf), .. SnippetSource.FilesUsedBy(files)],
            InstalledPackages())).EntryPoint!;

        _database = await PostgreSqlDatabase.StartAsync();
        _started = new TaskCompletionSource<WebApplication>(TaskCreationOptions.RunContinuationsAsynchronously);
        string[] arguments =
        [
            $"--ConnectionStrings:Orders={_database.ConnectionString}",
            "--urls=http://127.0.0.1:0", "--environment=Production", "--Logging:LogLevel:Default=Warning",
        ];
        _running = Task.Factory.StartNew(() => program.Invoke(null, [arguments]), TaskCreationOptions.LongRunning);

        var limit = Task.Delay(StartLimit);
        var first = await Task.WhenAny(_started.Task, _running, limit);
        if (first == limit)
        {
            Assert.Fail($"The walkthrough did not start within {StartLimit.TotalSeconds} seconds: something blocks its Program.cs before it serves.");
        }

        // The program ends before it starts only when it fails, and then says why.
        await first;
        _app = await _started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var address = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        _http = new HttpClient { BaseAddress = new Uri(address) };
        foreach (var (id, customer) in new[] { (Acme, "acme"), (AcmeToo, "acme two"), (Other, "globex") })
        {
            using var placed = await _http.PostAsJsonAsync("/v1/orders", new { id, customer });
            placed.StatusCode.Should().Be(HttpStatusCode.Created, await placed.Content.ReadAsStringAsync());
            placed.Headers.Location.Should().Be($"/v1/orders/{id}");
        }
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        _http?.Dispose();
        try
        {
            if (_app is not null)
            {
                _app.Lifetime.StopApplication();
                await _running!;
            }
        }
        finally
        {
            // Even when the program fails while it stops, which stays the error of this teardown.
            if (_database is not null)
            {
                await _database.DisposeAsync();
            }
        }
    }

    [Test]
    public async Task The_migration_creates_the_table_and_the_handler_fills_it()
    {
        var rows = await _database!.RowsAsync("SELECT customer, status, abs(extract(epoch FROM now() - created_at)) < 60 FROM orders ORDER BY customer");

        rows.Should().Equal("acme|placed|True", "acme two|placed|True", "globex|placed|True");
    }

    [Test]
    public async Task Every_order_leaves_its_event_in_the_outbox()
    {
        var messages = await _database!.RowsAsync("SELECT message_type, payload FROM outbox_data_entity");

        messages.Should().HaveCount(3).And.OnlyContain(message => message.StartsWith("OrderPlaced"));
        foreach (var id in new[] { Acme, AcmeToo, Other })
        {
            messages.Should().ContainSingle(message => message.Contains(id.ToString()));
        }
    }

    [Test]
    public async Task The_url_of_the_readme_filters_sorts_and_pages()
    {
        // GET /v1/orders?pageIndex=1&pageSize=20&filterBy=customer:ct(acme)&orderBy=createdAt:desc
        var url = ExampleUrl().Match(Readme.Find(KnownSnippet.Endpoints).Code);
        url.Success.Should().BeTrue("the endpoints show the URL they answer");

        var page = await _http.GetFromJsonAsync<JsonElement>(url.Groups["url"].Value);
        var second = await _http.GetFromJsonAsync<JsonElement>(url.Groups["url"].Value.Replace("pageIndex=1&pageSize=20", "pageIndex=2&pageSize=1"));

        Customers(page).Should().Equal("acme two", "acme");
        page.GetProperty("totalCount").GetInt64().Should().Be(2);
        Customers(second).Should().Equal("acme");
        second.GetProperty("totalCount").GetInt64().Should().Be(2);
    }

    [Test]
    public async Task An_order_is_found_or_answers_404()
    {
        (await _http.GetFromJsonAsync<JsonElement>($"/v1/orders/{Acme}")).GetProperty("customer").GetString().Should().Be("acme");
        (await AnswerAsync($"/v1/orders/{Guid.NewGuid()}")).Should().Be((404, "Entity not found"));
    }

    [Test]
    public async Task A_query_that_names_what_it_may_not_reach_answers_400() =>
        (await AnswerAsync("/v1/orders?orderBy=nope:desc")).Should().Be((400, "Invalid query"));

    [TestCase(nameof(NoDataFoundException), 404, "No data found")]
    [TestCase(nameof(InvalidEntityReferenceException), 400, "Invalid reference")]
    [TestCase(nameof(InvalidEntityRequestException), 422, "Validation failed")]
    [TestCase(nameof(ForbiddenAccessException), 403, "Forbidden")]
    [TestCase(nameof(DependencyNotFoundException), 500, "Dependency not found")]
    [TestCase("any other", 500, "Unexpected error")]
    public async Task Each_exception_answers_with_its_status(string exception, int status, string title) =>
        (await AnswerAsync($"/fail/{exception}")).Should().Be((status, title));

    private async Task<(int Status, string? Title)> AnswerAsync(string url)
    {
        using var response = await _http.GetAsync(url);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return ((int)response.StatusCode, problem.GetProperty("title").GetString());
    }

    private static IEnumerable<string?> Customers(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(order => order.GetProperty("customer").GetString());

    /// <summary>Steps 3 to 5, one after the other in <c>Program.cs</c>.</summary>
    private static string ProgramFile()
    {
        var root = SnippetSource.Of(Readme.Find(KnownSnippet.CompositionRoot));
        var handler = SnippetSource.Of(HandlerWithTheArmOfStep4());
        var endpoints = SnippetSource.Of(Readme.Find(KnownSnippet.Endpoints));
        return string.Join('\n', root.Usings, handler.Usings, endpoints.Usings, root.Body, handler.Body, Probe, endpoints.Body);
    }

    /// <summary>"give its <c>switch</c> one more arm", which goes before the one that takes everything.</summary>
    private static ReadmeBlock HandlerWithTheArmOfStep4()
    {
        var arm = ExtraArm().Match(Readme.Text);
        arm.Success.Should().BeTrue("step 4 of the walkthrough gives the arm to add");
        var handler = Readme.Find(KnownSnippet.ExceptionHandler);
        DefaultArm().Count(handler.Code).Should().Be(1);
        return handler with { Code = DefaultArm().Replace(handler.Code, match => $"{arm.Groups["arm"].Value}, {match.Value}") };
    }

    /// <summary>What the walkthrough tells the reader to install, and so all it may use.</summary>
    private static List<string> InstalledPackages()
    {
        var setup = Readme.Blocks.Single(block => block.Language == "bash" && block.Code.StartsWith("dotnet new web", StringComparison.Ordinal));
        return [.. AddedPackage().Matches(setup.Code).Select(match => match.Groups["package"].Value)];
    }

    [GeneratedRegex("one more arm: `(?<arm>[^`]+)`")]
    private static partial Regex ExtraArm();

    [GeneratedRegex(@"\b_ +=>")]
    private static partial Regex DefaultArm();

    [GeneratedRegex(@"// GET (?<url>\S+)")]
    private static partial Regex ExampleUrl();

    [GeneratedRegex(@"dotnet add package (?<package>\S+)")]
    private static partial Regex AddedPackage();
}
