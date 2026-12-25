using System.Linq.Expressions;
using eQuantic.Core.Application.Querying;
using eQuantic.Core.Data.Repository.Options;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Domain.Entities.Requests;
using eQuantic.Linq.Expressions;
using eQuantic.Linq.Web;

namespace eQuantic.Core.Readme.Tests;

/// <summary>What the snippets make of the query strings the README gives them.</summary>
[TestFixture]
public sealed class QueryStringSnippetTests
{
    [Test]
    public void The_url_becomes_a_predicate_and_its_sorts()
    {
        // GET /v1/products?pageIndex=1&pageSize=20&filterBy=total:gt(100),name:ct(pro)&orderBy=total:desc,name
        var url = Readme.Blocks.Single(block => block.Code.StartsWith("GET /v1/products?", StringComparison.Ordinal)).Code.Trim();
        var query = url.Split('?')[1].Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);
        var run = Compiled(KnownSnippet.QueryString)
            .Method<Func<PagedListRequest<Product>, (Expression<Func<Product, bool>>?, IReadOnlyList<QuerySort<Product>>)>>("QueryString");

        var (predicate, sorts) = run(new PagedListRequest<Product>
        {
            FilterBy = Filter<Product>(query["filterBy"]),
            OrderBy = SortingCollection<Product>.TryParse(query["orderBy"], null, out var order) ? order : null,
        });

        Product[] products = [new() { Name = "pro one", Total = 150 }, new() { Name = "basic", Total = 150 }, new() { Name = "pro two", Total = 10 }];
        products.Where(predicate!.Compile()).Select(product => product.Name).Should().Equal("pro one");
        sorts.Select(sort => $"{sort.Path} {sort.Direction}").Should().Equal("total Descending", "name Ascending");
    }

    [Test]
    public void Without_a_query_string_there_is_neither()
    {
        var run = Compiled(KnownSnippet.QueryString)
            .Method<Func<PagedListRequest<Product>, (Expression<Func<Product, bool>>?, IReadOnlyList<QuerySort<Product>>)>>("QueryString");

        var (predicate, sorts) = run(new PagedListRequest<Product>());

        predicate.Should().BeNull();
        sorts.Should().BeEmpty();
    }

    [Test]
    public void A_method_is_refused_until_it_is_allowed()
    {
        var request = new PagedListRequest<ProductData> { FilterBy = Filter<ProductData>("isLate():eq(true)") };
        var run = Compiled(KnownSnippet.AllowedMethod).Method<Func<PagedListRequest<ProductData>, QueryOptions<ProductData>>>("AllowedMethod");

        var refused = () => request.ToQueryOptions();

        refused.Should().Throw<ExpressionSerializationException>();
        run(request).Filter!.ToString().Should().Contain(nameof(ProductData.IsLate));
    }

    private static System.Reflection.Assembly Compiled(KnownSnippet snippet) =>
        SnippetCompiler.Load(SnippetCompiler.Compile([SnippetSource.FileOf(snippet)]));

    private static FilteringCollection<T> Filter<T>(string text) =>
        FilteringCollection<T>.TryParse(text, null, out var filter) ? filter! : throw new AssertionException($"{text} is not a filter.");
}
