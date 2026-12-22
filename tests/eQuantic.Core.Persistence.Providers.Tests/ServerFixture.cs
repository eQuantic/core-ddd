using DotNet.Testcontainers.Containers;

// Each fixture has a server of its own, so they start and run side by side.
[assembly: Parallelizable(ParallelScope.Fixtures)]

namespace eQuantic.Core.Persistence.Providers.Tests;

/// <summary>A server in a container for the tests of a fixture, ignored where there is no Docker to run it.</summary>
/// <typeparam name="TContainer">The container of the server.</typeparam>
public abstract class ServerFixture<TContainer> where TContainer : IContainer
{
    private TContainer? _container;
    private Exception? _startup;

    protected TContainer Container => _container!;

    protected abstract TContainer Build();

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        try
        {
            _container = Build();
            await _container.StartAsync();
        }
        catch (Exception exception)
        {
            _startup = exception;
        }
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    [SetUp]
    public void RequireTheServer()
    {
        if (_startup is null)
        {
            return;
        }

        var reason = $"{typeof(TContainer).Name} could not start (Docker required): {_startup.Message}";
        if (Environment.GetEnvironmentVariable("CORE_DDD_ENGINE_TESTS") == "required")
        {
            Assert.Fail(reason);
        }

        Assert.Ignore(reason);
    }
}
