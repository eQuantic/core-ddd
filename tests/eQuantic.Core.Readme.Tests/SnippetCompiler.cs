using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.AspNetCore.Builder;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Extensions.DependencyModel;

namespace eQuantic.Core.Readme.Tests;

/// <summary>Compiles what a reader would have in a new web project, and loads it.</summary>
public static class SnippetCompiler
{
    /// <summary>What a new web project imports without being asked (<c>ImplicitUsings</c> of Microsoft.NET.Sdk.Web).</summary>
    private const string ImplicitUsings = """
        global using global::Microsoft.AspNetCore.Builder;
        global using global::Microsoft.AspNetCore.Hosting;
        global using global::Microsoft.AspNetCore.Http;
        global using global::Microsoft.AspNetCore.Routing;
        global using global::Microsoft.Extensions.Configuration;
        global using global::Microsoft.Extensions.DependencyInjection;
        global using global::Microsoft.Extensions.Hosting;
        global using global::Microsoft.Extensions.Logging;
        global using global::System;
        global using global::System.Collections.Generic;
        global using global::System.IO;
        global using global::System.Linq;
        global using global::System.Net.Http;
        global using global::System.Net.Http.Json;
        global using global::System.Threading;
        global using global::System.Threading.Tasks;
        """;

    /// <summary>The C# a new project of this target framework is compiled as.</summary>
    private static readonly CSharpParseOptions Language = new(
#if NET10_0_OR_GREATER
        LanguageVersion.CSharp14
#else
        LanguageVersion.CSharp12
#endif
    );

    /// <summary>Every package the README is about, each with what it brings.</summary>
    public static IReadOnlyList<string> AllPackages { get; } =
    [
        "eQuantic.Core.Exceptions",
        "eQuantic.Core.Persistence.PostgreSql",
#if NET10_0_OR_GREATER
        "eQuantic.Core.Data.PostgreSql",
        "eQuantic.Core.CQS",
        "eQuantic.Core.CQS.Data",
#endif
    ];

    private static readonly Assembly Tests = typeof(SnippetCompiler).Assembly;
    private static readonly DependencyContext Dependencies = DependencyContext.Load(Tests)!;

    // Reading an assembly is most of the cost of compiling a snippet, so each is read once.
    private static readonly ConcurrentDictionary<string, MetadataReference> Read = new();
    private static int _compilations;

    /// <param name="files">The source files of the project.</param>
    /// <param name="packages">The packages it references: those of the README, when nobody says.</param>
    public static CSharpCompilation Compile(IEnumerable<string> files, IEnumerable<string>? packages = null)
    {
        var trees = files.Prepend(ImplicitUsings).Select(file => CSharpSyntaxTree.ParseText(file, Language)).ToList();
        var isProgram = trees.Any(tree => tree.GetCompilationUnitRoot().Members.Any(member => member is GlobalStatementSyntax));

        return CSharpCompilation.Create(
            // A name for each, since two assemblies of one name cannot both be loaded.
            $"ReadmeSnippet{Interlocked.Increment(ref _compilations)}",
            trees,
            References(packages ?? AllPackages),
            new CSharpCompilationOptions(
                isProgram ? OutputKind.ConsoleApplication : OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
    }

    /// <summary>What the compiler refuses, each error at its line of the README.</summary>
    public static IReadOnlyList<string> Errors(CSharpCompilation compilation) =>
        [.. compilation.GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString())];

    /// <summary>Loads what compiled, beside the tests, so that both see the same types.</summary>
    /// <param name="compilation">What to load.</param>
    /// <param name="resources">The files the project embeds, by their path in it.</param>
    public static Assembly Load(CSharpCompilation compilation, params (string Path, string Content)[] resources)
    {
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image, manifestResources: resources.Select(resource => new ResourceDescription(
            $"{compilation.AssemblyName}.{resource.Path.Replace('/', '.')}",
            () => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(resource.Content)),
            isPublic: true)));
        if (!emitted.Success)
        {
            throw new AssertionException("The snippets of README.md do not compile:\n" + string.Join('\n', Errors(compilation)));
        }

        image.Position = 0;
        return AssemblyLoadContext.GetLoadContext(Tests)!.LoadFromStream(image);
    }

    /// <summary>The <c>Run</c> a context of <see cref="KnownSnippet"/> puts around its snippet.</summary>
    public static TDelegate Method<TDelegate>(this Assembly assembly, string type) where TDelegate : Delegate =>
        assembly.GetType(type, throwOnError: true)!.GetMethod("Run")!.CreateDelegate<TDelegate>();

    /// <summary>
    /// The shared framework, the packages with all they depend on, and the types of ReaderTypes.cs. The tests have more
    /// than that beside them, and a snippet must not compile thanks to it.
    /// </summary>
    private static IEnumerable<MetadataReference> References(IEnumerable<string> packages)
    {
        var libraries = Dependencies.RuntimeLibraries.ToDictionary(library => library.Name, StringComparer.OrdinalIgnoreCase);
        var closure = new Dictionary<string, RuntimeLibrary>(StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<string>(packages);
        while (pending.TryDequeue(out var name))
        {
            if (!libraries.TryGetValue(name, out var library))
            {
                throw new AssertionException($"The tests do not reference {name}, so they cannot compile against it.");
            }

            if (closure.TryAdd(name, library))
            {
                // A dependency the shared framework already has is not a library of its own here.
                library.Dependencies.Select(dependency => dependency.Name).Where(libraries.ContainsKey).ToList().ForEach(pending.Enqueue);
            }
        }

        var output = Path.GetDirectoryName(Tests.Location)!;
        var packaged = closure.Values
            .SelectMany(library => library.GetDefaultAssemblyNames(Dependencies))
            .Select(assembly => Path.Combine(output, assembly.Name + ".dll"))
            .Where(File.Exists);

        string[] frameworks = [Path.GetDirectoryName(typeof(object).Assembly.Location)!, Path.GetDirectoryName(typeof(WebApplication).Assembly.Location)!];
        var shared = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .SelectMany(path => frameworks.Select(framework => Path.Combine(framework, Path.GetFileName(path))))
            .Where(File.Exists);

        return packaged.Append(Tests.Location).Concat(shared)
            .DistinctBy(Path.GetFileName)
            .Select(path => Read.GetOrAdd(path, file => MetadataReference.CreateFromFile(file)));
    }
}
