using System.Text.RegularExpressions;

namespace eQuantic.Core.Readme.Tests;

/// <summary>A fenced block of the README, as it is written.</summary>
/// <param name="Line">The line of the README its first line is on.</param>
/// <param name="Language">What the fence says it is, or nothing.</param>
/// <param name="Code">Its text, with the indentation it has in the file.</param>
public sealed record ReadmeBlock(int Line, string Language, string Code);

/// <summary>The README the build embedded, which is the one the packages ship.</summary>
public static partial class Readme
{
    public static string Text { get; } = Read();

    public static IReadOnlyList<ReadmeBlock> Blocks { get; } = [.. BlocksOf(Text)];

    public static IReadOnlyList<ReadmeBlock> Snippets { get; } =
        [.. Blocks.Where(block => block.Language == "csharp")];

    /// <summary>The snippet <paramref name="known"/> stands for.</summary>
    public static ReadmeBlock Find(KnownSnippet known)
    {
        var found = Snippets.Where(known.Is).ToList();
        return found.Count == 1
            ? found[0]
            : throw new InvalidOperationException(
                $"{found.Count} C# snippets of the README contain \"{known.Marker}\", which is how KnownSnippet.cs finds \"{known.Name}\".");
    }

    /// <summary>The fenced blocks of a Markdown text. A fence nobody closed is an error, not a block.</summary>
    public static IEnumerable<ReadmeBlock> BlocksOf(string markdown)
    {
        var lines = markdown.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var opening = Fence().Match(lines[index]);
            if (!opening.Success)
            {
                continue;
            }

            var first = index + 1;
            var last = Array.FindIndex(lines, first, line => line.Trim().StartsWith(opening.Groups["fence"].Value, StringComparison.Ordinal));
            if (last < 0)
            {
                throw new InvalidOperationException($"README.md({index + 1}): the fence opened here is never closed.");
            }

            yield return new ReadmeBlock(first + 1, opening.Groups["language"].Value, string.Join('\n', lines[first..last]) + "\n");
            index = last;
        }
    }

    private static string Read()
    {
        using var reader = new StreamReader(typeof(Readme).Assembly.GetManifestResourceStream("README.md")!);

        // A Windows checkout has CRLF.
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    [GeneratedRegex(@"^\s*(?<fence>`{3,}|~{3,})\s*(?<language>[^\s`]*)")]
    private static partial Regex Fence();
}
