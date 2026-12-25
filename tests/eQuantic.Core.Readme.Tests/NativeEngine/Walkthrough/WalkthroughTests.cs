using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using eQuantic.Core.Exceptions;

namespace eQuantic.Core.Readme.Tests.NativeEngine.Walkthrough;

/// <summary>What the README says of <see cref="WalkthroughProgram"/>, asked of it while it runs.</summary>
[TestFixture]
[Order(0)] // Before ShutdownTests, which has none.
public sealed partial class WalkthroughTests
{
    private static readonly Guid Acme = Guid.NewGuid();
    private static readonly Guid AcmeToo = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static HttpClient Http => WalkthroughProgram.Http;

    [OneTimeSetUp]
    public async Task PlaceOrdersAsync()
    {
        foreach (var (id, customer) in new[] { (Acme, "acme"), (AcmeToo, "acme two"), (Other, "globex") })
        {
            using var placed = await Http.PostAsJsonAsync("/v1/orders", new { id, customer });
            placed.StatusCode.Should().Be(HttpStatusCode.Created, await placed.Content.ReadAsStringAsync());
            placed.Headers.Location.Should().Be($"/v1/orders/{id}");
        }
    }

    [Test]
    public async Task The_migration_creates_the_table_and_the_handler_fills_it()
    {
        var rows = await WalkthroughProgram.Database.RowsAsync("SELECT customer, status, abs(extract(epoch FROM now() - created_at)) < 60 FROM orders ORDER BY customer");

        rows.Should().Equal("acme|placed|True", "acme two|placed|True", "globex|placed|True");
    }

    [Test]
    public async Task Every_order_leaves_its_event_in_the_outbox()
    {
        var messages = await WalkthroughProgram.Database.RowsAsync("SELECT message_type, payload FROM outbox_data_entity");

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

        var page = await Http.GetFromJsonAsync<JsonElement>(url.Groups["url"].Value);
        var second = await Http.GetFromJsonAsync<JsonElement>(url.Groups["url"].Value.Replace("pageIndex=1&pageSize=20", "pageIndex=2&pageSize=1"));

        Customers(page).Should().Equal("acme two", "acme");
        page.GetProperty("totalCount").GetInt64().Should().Be(2);
        Customers(second).Should().Equal("acme");
        second.GetProperty("totalCount").GetInt64().Should().Be(2);
    }

    [Test]
    public async Task An_order_is_found_or_answers_404()
    {
        (await Http.GetFromJsonAsync<JsonElement>($"/v1/orders/{Acme}")).GetProperty("customer").GetString().Should().Be("acme");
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
        using var response = await Http.GetAsync(url);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return ((int)response.StatusCode, problem.GetProperty("title").GetString());
    }

    private static IEnumerable<string?> Customers(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(order => order.GetProperty("customer").GetString());

    [GeneratedRegex(@"// GET (?<url>\S+)")]
    private static partial Regex ExampleUrl();
}
