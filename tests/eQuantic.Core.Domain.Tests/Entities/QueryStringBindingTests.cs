using System.Net;
using System.Reflection;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Domain.Entities.Requests;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace eQuantic.Core.Domain.Tests.Entities;

/// <summary>
/// The three ways a Minimal API reads a filter and a sort, over HTTP. The server is Kestrel, not a test server:
/// it is Kestrel that answers a <see cref="BadHttpRequestException"/> with its status code, while a test server
/// hands the exception to the client.
/// </summary>
[TestFixture("Production")]
[TestFixture("Development")]
public class QueryStringBindingTests(string environment)
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task StartServer()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        _app = builder.Build();
        _app.MapGet("/direct/filter", (FilteringCollection<ExampleEntity>? filterBy) => Describe(filterBy));
        _app.MapGet("/direct/sort", (SortingCollection<ExampleEntity>? orderBy) => Describe(orderBy));
        _app.MapGet("/query/filter", ([FromQuery] FilteringCollection<ExampleEntity>? filterBy) => Describe(filterBy));
        _app.MapGet("/query/sort", ([FromQuery] SortingCollection<ExampleEntity>? orderBy) => Describe(orderBy));
        _app.MapGet("/request/filter", ([AsParameters] PagedListRequest<ExampleEntity> request) => Describe(request.FilterBy));
        _app.MapGet("/request/sort", ([AsParameters] PagedListRequest<ExampleEntity> request) => Describe(request.OrderBy));
        _app.MapGet("/undecorated/filter", ([AsParameters] UndecoratedRequest request) => Describe(request.Filters));
        _app.MapGet("/undecorated/sort", ([AsParameters] UndecoratedRequest request) => Describe(request.Sorts));
        await _app.StartAsync();

        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    [OneTimeTearDown]
    public async Task StopServer()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [TestCase("/direct/filter?filterBy=total:nope(100)")]
    [TestCase("/direct/filter?filterBy=total:gt(100)&filterBy=total:nope(100)")]
    [TestCase("/direct/filter?filterBy=total:nope(100)&filterBy=total:gt(100)")]
    [TestCase("/direct/sort?orderBy=total:nope")]
    [TestCase("/direct/sort?orderBy=total:desc&orderBy=total:nope")]
    [TestCase("/undecorated/filter?filterBy=total:nope(100)")]
    [TestCase("/undecorated/sort?orderBy=total:nope")]
    [TestCase("/query/filter?filterBy=total:nope(100)")]
    [TestCase("/query/sort?orderBy=total:nope")]
    [TestCase("/request/filter?filterBy=total:nope(100)")]
    [TestCase("/request/sort?orderBy=total:nope")]
    public async Task An_invalid_value_is_a_bad_request(string address)
    {
        using var response = await _client.GetAsync(address);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestCase("/direct/filter?filterBy=total:gt(100)", "1")]
    [TestCase("/direct/filter?filterBy=total:gt(100)&filterBy=name:ct(a)", "2")]
    [TestCase("/direct/sort?orderBy=total:desc,name", "2")]
    [TestCase("/direct/sort?orderBy=total:desc&orderBy=name", "2")]
    [TestCase("/undecorated/filter?filterBy=total:gt(100)", "1")]
    [TestCase("/undecorated/sort?orderBy=total:desc,name", "2")]
    [TestCase("/query/filter?filterBy=total:gt(100)", "1")]
    [TestCase("/query/sort?orderBy=total:desc,name", "2")]
    [TestCase("/request/filter?filterBy=total:gt(100)", "1")]
    [TestCase("/request/sort?orderBy=total:desc,name", "2")]
    public async Task A_valid_value_reaches_the_handler(string address, string expected)
    {
        var answer = await _client.GetStringAsync(address);

        answer.Should().Be(expected);
    }

    [TestCase("/direct/filter", "0")]
    [TestCase("/direct/filter?filterBy=", "0")]
    [TestCase("/direct/filter?filterBy=%20", "0")]
    [TestCase("/direct/filter?filterBy=&filterBy=total:gt(100)", "1")]
    [TestCase("/direct/sort", "0")]
    [TestCase("/direct/sort?orderBy=", "0")]
    [TestCase("/direct/sort?orderBy=%20", "0")]
    [TestCase("/direct/sort?orderBy=&orderBy=total:desc", "1")]
    [TestCase("/query/filter", "null")]
    [TestCase("/query/sort", "null")]
    [TestCase("/request/filter", "null")]
    [TestCase("/request/sort", "null")]
    public async Task An_absent_or_empty_value_asks_for_nothing(string address, string expected)
    {
        var answer = await _client.GetStringAsync(address);

        answer.Should().Be(expected);
    }

    private static string Describe<T>(List<T>? items) => items is null ? "null" : items.Count.ToString();

    private sealed class UndecoratedRequest
    {
        public FilteringCollection<ExampleEntity>? Filters { get; set; }
        public SortingCollection<ExampleEntity>? Sorts { get; set; }
    }
}

/// <summary>What the refusal says, whoever turns it into an answer.</summary>
public class QueryStringRefusalTests
{
    [Test]
    public async Task A_refused_filter_names_its_parameter()
    {
        var bind = () => FilteringCollection<ExampleEntity>
            .BindAsync(Request("?filterBy=total:nope(100)"), Parameter(nameof(Unnamed), 0)).AsTask();

        var refusal = (await bind.Should().ThrowAsync<BadHttpRequestException>()).Which;
        refusal.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        refusal.Message.Should().Contain("\"filterBy\"").And.Contain("total:nope(100)");
    }

    [Test]
    public async Task A_refused_sort_names_its_parameter()
    {
        var bind = () => SortingCollection<ExampleEntity>
            .BindAsync(Request("?orderBy=total:nope"), Parameter(nameof(Unnamed), 1)).AsTask();

        var refusal = (await bind.Should().ThrowAsync<BadHttpRequestException>()).Which;
        refusal.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        refusal.Message.Should().Contain("\"orderBy\"").And.Contain("total:nope");
    }

    [Test]
    public async Task A_refusal_names_the_key_the_parameter_reads()
    {
        var filter = () => FilteringCollection<ExampleEntity>
            .BindAsync(Request("?where=total:nope(100)"), Parameter(nameof(Named), 0)).AsTask();
        var sort = () => SortingCollection<ExampleEntity>
            .BindAsync(Request("?sort=total:nope"), Parameter(nameof(Named), 1)).AsTask();

        (await filter.Should().ThrowAsync<BadHttpRequestException>()).Which.Message.Should().Contain("\"where\"");
        (await sort.Should().ThrowAsync<BadHttpRequestException>()).Which.Message.Should().Contain("\"sort\"");
    }

    private static HttpContext Request(string query) =>
        new DefaultHttpContext { Request = { QueryString = new QueryString(query) } };

    private static ParameterInfo Parameter(string method, int position) =>
        typeof(QueryStringRefusalTests).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters()[position];

    private static void Unnamed(
        FilteringCollection<ExampleEntity>? filterBy,
        SortingCollection<ExampleEntity>? orderBy)
    {
    }

    private static void Named(
        [FromQuery(Name = "where")] FilteringCollection<ExampleEntity>? filterBy,
        [FromQuery(Name = "sort")] SortingCollection<ExampleEntity>? orderBy)
    {
    }
}
