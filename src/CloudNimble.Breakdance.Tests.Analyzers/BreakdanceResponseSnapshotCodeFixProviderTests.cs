using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies.Http;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies BREAK7003 and the rename onto the response snapshot handlers.
    /// </summary>
    [TestClass]
    public class BreakdanceResponseSnapshotCodeFixProviderTests
    {

        #region Public Methods

        [TestMethod]
        public async Task Fix_RenamesTheHandlersAndThePath_AndLeavesADifferentTypeAndAString()
        {
            const string source = """
                using CloudNimble.Breakdance.Assemblies.Http;

                public class Sample
                {
                    public object Read() => new TestCacheReadDelegatingHandler("a");
                    public object Write() => new TestCacheWriteDelegatingHandler("b");
                    public string Path() => new TestCacheDelegatingHandlerBase("c").ResponseFilesPath;
                    public string Label => "TestCacheReadDelegatingHandler";
                }

                namespace Other
                {
                    public class TestCacheReadDelegatingHandler
                    {
                        public TestCacheReadDelegatingHandler() { }
                    }

                    public class Holder
                    {
                        public object Local() => new TestCacheReadDelegatingHandler();
                    }
                }
                """;

            var (fixedSource, diagnostics) = await ApplyFixesOneAtATime(source);

            fixedSource.Should().Contain("new ResponseSnapshotReplayHandler(\"a\")")
                .And.Contain("new ResponseSnapshotCaptureHandler(\"b\")")
                .And.Contain("new ResponseSnapshotHandlerBase(\"c\").ResponseSnapshotsPath")
                .And.Contain("\"TestCacheReadDelegatingHandler\"")
                .And.Contain("namespace Other")
                .And.Contain("public object Local() => new TestCacheReadDelegatingHandler();");
            fixedSource.Should().NotContain("new TestCacheDelegatingHandlerBase")
                .And.NotContain("new TestCacheWriteDelegatingHandler")
                .And.NotContain("new TestCacheReadDelegatingHandler(\"a\")");
            diagnostics.Where(diagnostic => diagnostic.Id == BreakdanceResponseSnapshotCodeFixProvider.DiagnosticId
                && diagnostic.Location.GetLineSpan().Path.EndsWith("Handlers.cs", StringComparison.Ordinal))
                .Should().BeEmpty();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Applies the code fix to every BREAK7003 in a source file, one at a time.
        /// </summary>
        /// <param name="source">The source file.</param>
        /// <returns>The fixed source, and the diagnostics of the fixed compilation.</returns>
        private static async Task<(string Source, System.Collections.Generic.IReadOnlyList<Diagnostic> Diagnostics)> ApplyFixesOneAtATime(string source)
        {
            using var workspace = new AdhocWorkspace();
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Append(typeof(ResponseSnapshotHandlerBase).Assembly.Location)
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
            var document = workspace.AddDocument(project.Id, "Handlers.cs", SourceText.From(source));
            var solution = await FixAllTestHarness.ApplyFixesOneAtATime(document, new BreakdanceResponseSnapshotCodeFixProvider(), FixAllScope.Document);
            document = solution.GetDocument(document.Id)!;
            var compilation = await document.Project.GetCompilationAsync();

            return ((await document.GetTextAsync()).ToString(), compilation!.GetDiagnostics());
        }

        #endregion

    }

}
