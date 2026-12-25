using eQuantic.Core.Application.Querying;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Domain.Entities.Requests;
using eQuantic.Linq.Expressions;
using eQuantic.Linq.Web;
using FluentAssertions;

namespace eQuantic.Core.Persistence.Tests.Querying;

public class PagedListRequestExtensionsTests
{
    public class Account
    {
        public string Name { get; set; } = string.Empty;

        public decimal Total { get; set; }

        public bool IsLate() => Total > 10m;

        private string Secret { get; set; } = "s3cret";
    }

    private static PagedListRequest<Account> Request(string? filterBy, string? orderBy)
    {
        FilteringCollection<Account>? filter = null;
        SortingCollection<Account>? sort = null;
        if (filterBy is not null)
        {
            FilteringCollection<Account>.TryParse(filterBy, null, out filter).Should().BeTrue();
        }

        if (orderBy is not null)
        {
            SortingCollection<Account>.TryParse(orderBy, null, out sort).Should().BeTrue();
        }

        return new PagedListRequest<Account>(null, null, filter, sort);
    }

    // GHSA-f532-7cqm-9v5v: what a client writes in the address never reads what the entity keeps to itself, nor
    // passes for a request with no filter.
    [TestCase("secret:sw(s3)", null)]
    [TestCase("isLate():eq(true)", null)]
    [TestCase(null, "secret:desc")]
    [TestCase(null, "isLate():desc")]
    public void A_query_string_reaches_only_what_the_entity_makes_public(string? filterBy, string? orderBy)
    {
        var request = Request(filterBy, orderBy);

        var byDefault = () => request.ToQueryOptions();
        var withOptions = () => request.ToQueryOptions(new QueryStringOptions());

        byDefault.Should().Throw<ExpressionSerializationException>();
        withOptions.Should().Throw<ExpressionSerializationException>();
    }

    [Test]
    public void A_method_the_host_allows_is_reached_by_the_filter_and_by_the_sort()
    {
        var request = Request("isLate():eq(true)", "isLate():desc,name");
        var allowed = new QueryStringOptions().AllowMethods(typeof(Account), nameof(Account.IsLate));

        var act = () => request.ToQueryOptions(allowed);

        act.Should().NotThrow();
        request.GetFilterPredicate(allowed)!.Compile()(new Account { Total = 20m }).Should().BeTrue();
        request.GetSorts(allowed)[0].KeySelector.Compile().DynamicInvoke(new Account { Total = 20m }).Should().Be(true);
    }

    [Test]
    public void A_request_with_no_options_takes_the_defaults()
    {
        var request = Request("total:gt(100),name.toLower():eq(maria)", "total:desc,name");

        var act = () => request.ToQueryOptions();

        act.Should().NotThrow();
        request.GetFilterPredicate()!.Compile()(new Account { Total = 150m, Name = "Maria" }).Should().BeTrue();
        request.GetSorts(null).Select(sort => sort.Path).Should().Equal("total", "name");
    }
}
