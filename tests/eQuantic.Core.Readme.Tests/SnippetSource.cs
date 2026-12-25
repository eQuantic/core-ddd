using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace eQuantic.Core.Readme.Tests;

/// <summary>
/// The text of a snippet in its two halves, since a context goes between them. Both say which line of the README they
/// are, so that the compiler reports an error where the reader would look for it.
/// </summary>
public sealed record SnippetSource(string Usings, string Body)
{
    public static SnippetSource Of(ReadmeBlock snippet)
    {
        var end = Parse(snippet).Usings is { Count: > 0 } usings ? usings.FullSpan.End : 0;
        return new SnippetSource(
            At(snippet.Line, snippet.Code[..end]),
            At(snippet.Line + LinesIn(snippet.Code[..end]), snippet.Code[end..]));
    }

    /// <summary>The file a reader has once the snippet is in its place.</summary>
    public static string FileOf(KnownSnippet known)
    {
        var source = Of(Readme.Find(known));
        return string.Join('\n', source.Usings, known.Before, source.Body, known.After);
    }

    /// <summary>The files of the snippets these are read after, each of them once.</summary>
    public static IEnumerable<string> FilesUsedBy(params KnownSnippet[] snippets) =>
        snippets.SelectMany(Closure).Distinct().Except(snippets).Select(used => used.OnlyType is null ? FileOf(used) : FileOfType(used, used.OnlyType));

    /// <summary>One type of a snippet that is a program, under the <c>using</c> lines of that snippet.</summary>
    private static string FileOfType(KnownSnippet known, string name)
    {
        var snippet = Readme.Find(known);
        var type = Parse(snippet).Members.OfType<TypeDeclarationSyntax>().Single(member => member.Identifier.Text == name);
        return string.Join('\n', Of(snippet).Usings, At(snippet.Line + LinesIn(snippet.Code[..type.FullSpan.Start]), type.ToFullString()));
    }

    private static IEnumerable<KnownSnippet> Closure(KnownSnippet known) => known.Uses.SelectMany(Closure).Append(known);

    private static CompilationUnitSyntax Parse(ReadmeBlock snippet) =>
        CSharpSyntaxTree.ParseText(snippet.Code).GetCompilationUnitRoot();

    private static int LinesIn(string text) => text.Count(character => character == '\n');

    private static string At(int line, string code) => $"#line {line} \"README.md\"\n{code}\n#line default";
}
