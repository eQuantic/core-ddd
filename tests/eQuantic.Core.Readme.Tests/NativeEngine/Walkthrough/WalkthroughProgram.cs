using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using eQuantic.Core.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace eQuantic.Core.Readme.Tests.NativeEngine.Walkthrough;

/// <summary>
/// The section "End-to-end walkthrough", followed to the letter: its files, with the packages it installs, as one
/// program that serves HTTP over PostgreSQL. The fixtures of this namespace share it, until <see cref="ShutdownTests"/>
/// stops it.
/// </summary>
[SetUpFixture]
public sealed partial class WalkthroughProgram
{
    /// <summary>
    /// Comes after the exception handler, where the README says to throw "anywhere": its own example of that behind a
    /// route, and what <see cref="Observe"/> adds.
    /// </summary>
    [StringSyntax("C#")]
    private const string Probe = """
        app.MapGet("/v1/orders/{id:guid}", async (Guid id, eQuantic.Core.Persistence.Repositories.IAggregateRepository<Order, OrderData, Guid> orders) =>
            Results.Ok(await FindOrder.Run(orders, id)));
        eQuantic.Core.Readme.Tests.NativeEngine.Walkthrough.WalkthroughProgram.Observe(app);
        """;

    /// <summary>Room for a cold start and the migration on a slow runner.</summary>
    private static readonly TimeSpan StartLimit = TimeSpan.FromSeconds(60);

    /// <summary>Longer than the 30 seconds the host gives its own services, whose error says more than this limit.</summary>
    private static readonly TimeSpan StopLimit = TimeSpan.FromSeconds(60);

    private static TaskCompletionSource<WebApplication> _started = new();
    private static PostgreSqlDatabase? _database;
#pragma warning disable NUnit1032 // Nothing to dispose: a task holds no resource here, and one that still runs refuses it.
    private static Task? _running;
#pragma warning restore NUnit1032

    /// <summary>Of the program while it runs, and null once <see cref="StopAsync"/> was called.</summary>
    private static IHostApplicationLifetime? _lifetime;

    public static PostgreSqlDatabase Database => _database!;

    public static HttpClient Http { get; private set; } = null!;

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

    /// <summary>Stops the program and waits for it to end. What it throws on its way out is thrown here.</summary>
    public static async Task StopAsync()
    {
        var lifetime = _lifetime!;
        _lifetime = null;
        Http?.Dispose();

        // On a thread of its own, since it runs the callbacks of the program, and one that blocks would block the limit.
        _ = Task.Run(lifetime.StopApplication);
        if (await Task.WhenAny(_running!, Task.Delay(StopLimit)) != _running)
        {
            Assert.Fail($"The walkthrough did not stop within {StopLimit.TotalSeconds} seconds: something blocks its shutdown.");
        }

        await _running!;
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
        var app = await _started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        _lifetime = app.Lifetime;

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        Http = new HttpClient { BaseAddress = new Uri(address) };
    }

    [OneTimeTearDown]
    public async Task RemoveAsync()
    {
        try
        {
            // Only when ShutdownTests did not run, as a filter may leave it out: `dotnet test` prints what fails here,
            // and still succeeds.
            if (_lifetime is not null)
            {
                await StopAsync();
            }
        }
        finally
        {
            if (_database is not null)
            {
                await _database.DisposeAsync();
            }
        }
    }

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

    [GeneratedRegex(@"dotnet add package (?<package>\S+)")]
    private static partial Regex AddedPackage();
}
