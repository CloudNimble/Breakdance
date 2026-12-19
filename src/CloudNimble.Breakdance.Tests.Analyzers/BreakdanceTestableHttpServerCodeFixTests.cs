using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies BREAK7004 and BREAK7005 for <c>AspNetCoreTestHelpers.GetTestableHttpServer</c>.
    /// </summary>
    [TestClass]
    public class BreakdanceTestableHttpServerCodeFixTests
    {

        #region Fields

        private const string Helpers = """
            using System.Threading.Tasks;
            using CloudNimble.Breakdance.AspNetCore;

            namespace CloudNimble.Breakdance.AspNetCore
            {
                public static class AspNetCoreTestHelpers
                {
                    [System.Obsolete("Please use GetTestableHttpServerAsync instead.", false, DiagnosticId = "BREAK7004")]
                    public static object GetTestableHttpServer() => GetTestableHttpServer(null);
                    [System.Obsolete("Please use GetTestableHttpServerAsync instead.", false, DiagnosticId = "BREAK7004")]
                    public static object GetTestableHttpServer(System.Action<object> registration) => null;
                    public static Task<object> GetTestableHttpServerAsync() => Task.FromResult<object>(null);
                    public static Task<object> GetTestableHttpServerAsync(System.Action<object> registration) => Task.FromResult<object>(null);
                }
            }

            """;

        #endregion

        #region Public Methods

        [TestMethod]
        public async Task Fix_AnAsyncCaller_AwaitsTheAsyncMethod_AndLeavesASyncCallerAndAnotherType()
        {
            var source = Helpers + """
                public class Sample
                {
                    public async Task Already()
                    {
                        var server = AspNetCoreTestHelpers.GetTestableHttpServer(null);
                        AspNetCoreTestHelpers.GetTestableHttpServer();
                    }

                    public void Sync()
                    {
                        AspNetCoreTestHelpers.GetTestableHttpServer();
                    }
                }

                namespace Other
                {
                    public static class AspNetCoreTestHelpers
                    {
                        public static object GetTestableHttpServer() => null;
                    }

                    public class Holder
                    {
                        public async Task Local()
                        {
                            AspNetCoreTestHelpers.GetTestableHttpServer();
                        }
                    }
                }
                """;

            var (fixedSource, diagnostics) = await ApplyAsync(source, new BreakdanceTestableHttpServerAsyncCodeFixProvider(), new BreakdanceTestableHttpServerAnalyzer());
            fixedSource.Should().Contain("public static object GetTestableHttpServer() => GetTestableHttpServer(null);");
            fixedSource.Should().Contain("var server = await AspNetCoreTestHelpers.GetTestableHttpServerAsync(null);");
            fixedSource.Should().Contain("await AspNetCoreTestHelpers.GetTestableHttpServerAsync();");
            Caller(fixedSource, "public void Sync()").Should().Contain("GetTestableHttpServer();").And.NotContain("Async");
            Caller(fixedSource, "public async Task Local()").Should().Contain("GetTestableHttpServer();").And.NotContain("Async");
            diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "BREAK7004");
            diagnostics.Should().Contain(diagnostic => diagnostic.Id == "BREAK7005");
        }

        [TestMethod]
        public async Task Fix_ASyncCaller_BecomesAsync_AndAwaitsTheCall()
        {
            var source = Helpers + """
                public class Sample
                {
                    public object Build() => AspNetCoreTestHelpers.GetTestableHttpServer(null);

                    public void Run()
                    {
                        AspNetCoreTestHelpers.GetTestableHttpServer();
                        void Local() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    }

                    public async Task Already() => AspNetCoreTestHelpers.GetTestableHttpServer();
                }
                """;

            var (fixedSource, diagnostics) = await ApplyAsync(source, new BreakdanceTestableHttpServerSyncCodeFixProvider(), new BreakdanceTestableHttpServerAnalyzer());

            fixedSource.Should().Contain("public async Task<object> Build() => await AspNetCoreTestHelpers.GetTestableHttpServerAsync(null);");
            fixedSource.Should().Contain("public async Task Run()");
            fixedSource.Should().Contain("await AspNetCoreTestHelpers.GetTestableHttpServerAsync();");
            fixedSource.Should().Contain("async Task Local() { await AspNetCoreTestHelpers.GetTestableHttpServerAsync(); }");
            fixedSource.Should().Contain("public async Task Already() => AspNetCoreTestHelpers.GetTestableHttpServer();");
            diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "BREAK7005");
        }

        [TestMethod]
        public async Task Analyze_AFieldAndAConstructor_ReportBreak7005_AndOfferNoFix()
        {
            var source = Helpers + """
                public class Sample
                {
                    public object Server = AspNetCoreTestHelpers.GetTestableHttpServer();

                    public Sample()
                    {
                        AspNetCoreTestHelpers.GetTestableHttpServer();
                    }
                }
                """;

            var document = Document(source);
            var diagnostics = await DiagnosticsAsync(document, new BreakdanceTestableHttpServerAnalyzer());
            var reported = diagnostics.Where(diagnostic => diagnostic.Id == "BREAK7005").ToList();

            reported.Should().HaveCount(2);
            foreach (var diagnostic in reported)
            {
                (await ActionsAsync(document, diagnostic, new BreakdanceTestableHttpServerSyncCodeFixProvider())).Should().BeEmpty();
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// The text of <paramref name="source"/> from <paramref name="start"/> through the following closing brace.
        /// </summary>
        /// <param name="source">The fixed source.</param>
        /// <param name="start">The caller declaration to slice from.</param>
        /// <returns>That caller.</returns>
        private static string Caller(string source, string start)
        {
            var index = source.IndexOf(start, StringComparison.Ordinal);
            index.Should().BeGreaterThanOrEqualTo(0);
            var end = source.IndexOf('}', index);

            return source.Substring(index, end - index);
        }

        /// <summary>
        /// Applies <paramref name="provider"/> once for each of its diagnostics.
        /// </summary>
        /// <param name="source">The source file, including the helper stub.</param>
        /// <param name="provider">The code fix.</param>
        /// <param name="analyzer">The analyzer that reports the fix's id.</param>
        /// <returns>The fixed source, and the analyzer diagnostics that remain.</returns>
        private static async Task<(string Source, IReadOnlyList<Diagnostic> Diagnostics)> ApplyAsync(
            string source,
            CodeFixProvider provider,
            Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer analyzer)
        {
            var document = Document(source);
            var solution = await FixAllTestHarness.ApplyFixesOneAtATime(document, provider, FixAllScope.Document, analyzer);
            document = solution.GetDocument(document.Id)!;

            return ((await document.GetTextAsync()).ToString(), await DiagnosticsAsync(document, analyzer));
        }

        /// <summary>
        /// The code actions <paramref name="provider"/> offers for <paramref name="diagnostic"/>.
        /// </summary>
        private static async Task<IReadOnlyList<CodeAction>> ActionsAsync(Document document, Diagnostic diagnostic, CodeFixProvider provider)
        {
            var actions = new List<CodeAction>();
            var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
            await provider.RegisterCodeFixesAsync(context);

            return actions;
        }

        /// <summary>
        /// Analyzer diagnostics in <paramref name="document"/>.
        /// </summary>
        private static async Task<IReadOnlyList<Diagnostic>> DiagnosticsAsync(
            Document document,
            Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer analyzer)
        {
            var compilation = await document.Project.GetCompilationAsync();
            return await compilation!.WithAnalyzers([analyzer], document.Project.AnalyzerOptions).GetAnalyzerDiagnosticsAsync();
        }

        /// <summary>
        /// A compilation of <paramref name="source"/>.
        /// </summary>
        private static Document Document(string source)
        {
            var workspace = new AdhocWorkspace();
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Select(path => MetadataReference.CreateFromFile(path));
            var project = workspace.AddProject(ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Create(),
                "Consumer",
                "Consumer",
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                metadataReferences: references));

            return workspace.AddDocument(project.Id, "Servers.cs", SourceText.From(source));
        }

        #endregion

    }

}
