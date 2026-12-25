using System.Globalization;
using System.Text.RegularExpressions;

namespace eQuantic.Core.Readme.Tests;

[TestFixture]
public sealed partial class ReadmeSnippetTests
{
    private static readonly KnownSnippet[] Programs = [KnownSnippet.EntityEquality, KnownSnippet.AggregateEvents, KnownSnippet.ValueEquality];

    [Test]
    public void Every_snippet_is_known()
    {
        var problems = Readme.Snippets
            .Select(snippet => (Snippet: snippet, Known: KnownSnippet.All.Where(known => known.Is(snippet)).ToList()))
            .Where(match => match.Known.Count != 1)
            .Select(match => $"README.md({match.Snippet.Line}): " + (match.Known.Count == 0
                ? "no test knows this snippet. Describe it in KnownSnippet.cs."
                : $"this snippet is taken for {string.Join(" and ", match.Known)}. Give each a marker of its own in KnownSnippet.cs."))
            .Concat(KnownSnippet.All
                .Select(known => (Known: known, Count: Readme.Snippets.Count(known.Is)))
                .Where(match => match.Count != 1)
                .Select(match => $"{match.Count} snippets of the README contain \"{match.Known.Marker}\", the marker of \"{match.Known}\" in KnownSnippet.cs."));

        string.Join('\n', problems).Should().BeEmpty();
    }

    /// <summary>C# under another label, or under none, would be read by people and by no test.</summary>
    [Test]
    public void Every_block_says_what_it_is()
    {
        string[] known = ["csharp", "bash", "mermaid", ""];

        var problems = Readme.Blocks
            .Where(block => !known.Contains(block.Language) || (block.Language == "" && block.Code.Contains(';')))
            .Select(block => $"README.md({block.Line}): a block of \"{block.Language}\". If it is C#, label it csharp.");

        string.Join('\n', problems).Should().BeEmpty();
    }

    [TestCaseSource(typeof(KnownSnippet), nameof(KnownSnippet.Compilable))]
    public void It_compiles_with_its_own_usings_alone(KnownSnippet snippet)
    {
        var compilation = SnippetCompiler.Compile([SnippetSource.FileOf(snippet), .. SnippetSource.FilesUsedBy(snippet)]);

        string.Join('\n', SnippetCompiler.Errors(compilation)).Should().BeEmpty("a reader pastes it as it is");
    }

    [TestCaseSource(nameof(Programs))]
    public void It_prints_what_its_comments_say(KnownSnippet snippet)
    {
        var promised = Promise().Matches(Readme.Find(snippet).Code).Select(match => match.Groups["value"].Value).ToList();
        promised.Should().NotBeEmpty();
        var program = SnippetCompiler.Load(SnippetCompiler.Compile([SnippetSource.FileOf(snippet)])).EntryPoint!;

        using var written = new StringWriter(CultureInfo.InvariantCulture);
        var console = Console.Out;
        Console.SetOut(written);
        try
        {
            program.Invoke(null, [Array.Empty<string>()]);
        }
        finally
        {
            Console.SetOut(console);
        }

        written.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Should().Equal(promised);
    }

    // Console.WriteLine(...);   // True  — same identity
    [GeneratedRegex(@"Console\.WriteLine\(.*\);\s*//\s*(?<value>\S+)")]
    private static partial Regex Promise();
}
