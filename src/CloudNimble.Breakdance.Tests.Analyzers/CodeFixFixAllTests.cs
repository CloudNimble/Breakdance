using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Extensions.MSTest2;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Runs every Breakdance code fix through Fix All at Document, Project and Solution scope, with the diagnostics
    /// Visual Studio supplies.
    /// </summary>
    [TestClass]
    public class CodeFixFixAllTests
    {

        #region Fields

        private const string HeadlessStubs = """
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            namespace CloudNimble.Breakdance.AspNetCore.Headless
            {
                public class AspNetCoreHeadlessBreakdanceTestBase : CloudNimble.Breakdance.Assemblies.BreakdanceTestBase { }
            }
            namespace CloudNimble.Breakdance.Blazor.Headless
            {
                public enum InteractiveMode { Server = 0, WebAssembly = 1, Auto = 2 }
                public class CircuitAssertions
                {
                    public CircuitAssertions ShouldHaveOpened() => this;
                    public CircuitAssertions ShouldHaveHandledEvents() => this;
                }
                public class BlazorHeadlessBreakdanceTestBase : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    public InteractiveMode Mode { get; set; }
                    public CircuitAssertions Circuit { get; } = new CircuitAssertions();
                    public void UseClientAssembly<TClient>() { }
                    public void UseClientAssembly<TClient>(InteractiveMode mode) { }
                }
                public class BlazorHeadlessBreakdanceTestBase<TRoot> : BlazorHeadlessBreakdanceTestBase { }
            }
            public class App { }
            public class Client { }
            """;

        private const string ServerStub = """
            using System.Threading.Tasks;
            namespace CloudNimble.Breakdance.AspNetCore
            {
                public static class AspNetCoreTestHelpers
                {
                    [System.Obsolete("Please use GetTestableHttpServerAsync instead.", false, DiagnosticId = "BREAK7004")]
                    public static object GetTestableHttpServer() => null;
                    [System.Obsolete("Please use GetTestableHttpServerAsync instead.", false, DiagnosticId = "BREAK7004")]
                    public static object GetTestableHttpServer(System.Action<object> registration) => null;
                    public static Task<object> GetTestableHttpServerAsync() => Task.FromResult<object>(null);
                    public static Task<object> GetTestableHttpServerAsync(System.Action<object> registration) => Task.FromResult<object>(null);
                }
            }

            """;

        private const string Untouched = "public class Untouched { }";

        #endregion

        #region Public Methods

        /// <summary>
        /// Fails when an exported code fix has no row in <see cref="Cases"/>.
        /// </summary>
        [TestMethod]
        public void EveryExportedCodeFix_HasAFixAllRow()
        {
            var exported = typeof(BreakdancePartialClassCodeFixProvider).Assembly.GetTypes()
                .Where(type => type.GetCustomAttributes(typeof(ExportCodeFixProviderAttribute), inherit: false).Any())
                .Select(type => type.FullName);
            Cases().Select(arguments => ((CodeFixCase)arguments[0]).ProviderType.FullName)
                .Should().BeEquivalentTo(exported);
        }

        /// <summary>
        /// Fix All and one-at-a-time agree, documents outside the scope stay put, the id is gone, and the result compiles.
        /// </summary>
        /// <param name="codeFix">The code fix and the solution that triggers it.</param>
        [TestMethod]
        [DynamicData(nameof(Cases))]
        public async Task FixAll_MatchesApplyingEachFixOnItsOwn(CodeFixCase codeFix)
        {
            foreach (var scope in new[] { FixAllScope.Document, FixAllScope.Project, FixAllScope.Solution })
            {
                using var workspace = CreateWorkspace(codeFix);
                var trigger = workspace.CurrentSolution.Projects.Single(project => project.Name == "Consumer")
                    .Documents.Single(document => document.Name == "Two.cs");
                var before = await TextsAsync(workspace.CurrentSolution).ConfigureAwait(false);
                var provider = codeFix.CreateProvider();

                var oneAtATime = await FixAllTestHarness.ApplyFixesOneAtATime(trigger, provider, scope, codeFix.Analyzers).ConfigureAwait(false);
                var fixAll = await FixAllTestHarness.FixAll(trigger, provider, scope, codeFix.Analyzers).ConfigureAwait(false);

                var fixedTexts = await TextsAsync(fixAll).ConfigureAwait(false);
                var sequentialTexts = await TextsAsync(oneAtATime).ConfigureAwait(false);
                fixedTexts.Should().Equal(sequentialTexts, "Fix All at {0} has to match applying each fix on its own", scope);
                foreach (var (id, text) in before)
                {
                    if (!InScope(workspace.CurrentSolution, trigger, scope, id))
                    {
                        fixedTexts[id].Should().Be(text, "a document outside {0} stays unchanged", scope);
                    }
                }

                var ids = provider.FixableDiagnosticIds;
                foreach (var project in fixAll.Projects)
                {
                    if (scope == FixAllScope.Document && project.Id != trigger.Project.Id)
                    {
                        continue;
                    }

                    if (scope == FixAllScope.Project && project.Id != trigger.Project.Id)
                    {
                        continue;
                    }

                    var diagnostics = await DiagnosticsAsync(project, codeFix.Analyzers).ConfigureAwait(false);
                    if (scope == FixAllScope.Document)
                    {
                        var tree = await fixAll.GetDocument(trigger.Id)!.GetSyntaxTreeAsync().ConfigureAwait(false);
                        diagnostics = diagnostics.Where(diagnostic => diagnostic.Location.SourceTree == tree).ToList();
                    }

                    diagnostics.Should().NotContain(diagnostic => ids.Contains(diagnostic.Id), "Fix All at {0} leaves none of its diagnostics", scope);
                    if (scope != FixAllScope.Document)
                    {
                        await CompilesAsync(project).ConfigureAwait(false);
                    }
                }
            }
        }

        /// <summary>
        /// A file linked into two projects is edited once when Fix All runs at Project or Solution scope.
        /// </summary>
        [TestMethod]
        public async Task LinkedFile_ProjectAndSolutionEditBreak7000Once()
        {
            const string source = "using CloudNimble.Breakdance.Assemblies; public static class Generators { [BreakdanceManifestGenerator] public static void Write() { } }";
            const string expected = "using CloudNimble.Breakdance.Assemblies; public static class Generators { [BreakdanceBaseline] public static void Write() { } }";
            var filePath = Path.Combine(Path.GetTempPath(), "BreakdanceLinked", "Generators.cs");

            foreach (var scope in new[] { FixAllScope.Project, FixAllScope.Solution })
            {
                using var workspace = new AdhocWorkspace();
                var first = AddProject(workspace, "Consumer", ReferenceSet.Assemblies, LanguageVersion.Latest);
                var second = AddProject(workspace, "Other", ReferenceSet.Assemblies, LanguageVersion.Latest);
                var trigger = AddDocument(workspace, first, "Generators.cs", source, filePath);
                AddDocument(workspace, second, "Generators.cs", source, filePath);

                var solution = await FixAllTestHarness.FixAll(trigger, new BreakdanceManifestGeneratorCodeFixProvider(), scope).ConfigureAwait(false);

                foreach (var document in solution.Projects.SelectMany(project => project.Documents))
                {
                    var text = (await document.GetTextAsync().ConfigureAwait(false)).ToString();
                    text.Should().Be(expected);
                    text.Split(["BreakdanceBaseline"], StringSplitOptions.None).Should().HaveCount(2, "the shared file is edited once");
                }
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Adds a document, optionally at a path shared with a document in another project.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <param name="projectId">The project that owns the document.</param>
        /// <param name="name">The document name.</param>
        /// <param name="source">The source.</param>
        /// <param name="filePath">The path. The same path in two projects is a linked file.</param>
        /// <returns>The document.</returns>
        private static Document AddDocument(AdhocWorkspace workspace, ProjectId projectId, string name, string source, string filePath)
        {
            var id = DocumentId.CreateNewId(projectId);
            workspace.AddDocument(DocumentInfo.Create(
                id,
                name,
                loader: TextLoader.From(TextAndVersion.Create(SourceText.From(source), VersionStamp.Create(), filePath)),
                filePath: filePath));
            return workspace.CurrentSolution.GetDocument(id)!;
        }

        /// <summary>
        /// Adds a C# project with the references a consumer of this code fix has.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <param name="name">The project name.</param>
        /// <param name="references">Which references the project needs.</param>
        /// <param name="languageVersion">The C# version the project compiles with.</param>
        /// <returns>The project id.</returns>
        private static ProjectId AddProject(AdhocWorkspace workspace, string name, ReferenceSet references, LanguageVersion languageVersion)
        {
            var project = workspace.AddProject(ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Create(),
                name,
                name,
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                parseOptions: new CSharpParseOptions(languageVersion),
                metadataReferences: MetadataReferences(references)));
            return project.Id;
        }

        /// <summary>
        /// One row per exported code fix. The first project has two diagnostics in <c>Two.cs</c>, one in <c>One.cs</c>, and
        /// none in <c>Quiet.cs</c>. The second project has one diagnostic.
        /// </summary>
        /// <returns>The rows.</returns>
        private static IEnumerable<object[]> Cases()
        {
            yield return
            [
                Case(
                    typeof(BreakdancePartialClassCodeFixProvider),
                    () => new BreakdancePartialClassCodeFixProvider(),
                    [new BreakdanceBaselineAnalyzer()],
                    ReferenceSet.Assemblies,
                    LanguageVersion.Latest,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    public class Alpha { [BreakdanceBaseline] public void Write(string projectPath) { } }
                    public class Beta { [BreakdanceBaseline] public void Write(string projectPath) { } }
                    """,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    public class Gamma { [BreakdanceBaseline] public void Write(string projectPath) { } }
                    """,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    public class Delta { [BreakdanceBaseline] public void Write(string projectPath) { } }
                    """),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceManifestGeneratorCodeFixProvider),
                    () => new BreakdanceManifestGeneratorCodeFixProvider(),
                    [],
                    ReferenceSet.Assemblies,
                    LanguageVersion.Latest,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    public static class Alpha { [BreakdanceManifestGenerator] public static void Write() { } [BreakdanceManifestGenerator] public static void WriteToo() { } }
                    """,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    public static class Gamma { [BreakdanceManifestGenerator] public static void Write() { } }
                    """,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    public static class Delta { [BreakdanceManifestGenerator] public static void Write() { } }
                    """),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceMSTestBaseCodeFixProvider),
                    () => new BreakdanceMSTestBaseCodeFixProvider(),
                    [new BreakdanceMSTestBaseAnalyzer()],
                    ReferenceSet.MSTestBase,
                    LanguageVersion.Latest,
                    """
                    using CloudNimble.Breakdance.Extensions.MSTest2;
                    public class Alpha : BreakdanceMSTestBase { public string A() => TestContext.TestName; }
                    public class Beta : BreakdanceMSTestBase { public string B() => TestContext.TestName; }
                    """,
                    """
                    using CloudNimble.Breakdance.Extensions.MSTest2;
                    public class Gamma : BreakdanceMSTestBase { public string C() => TestContext.TestName; }
                    """,
                    """
                    using CloudNimble.Breakdance.Extensions.MSTest2;
                    public class Delta : BreakdanceMSTestBase { public string D() => TestContext.TestName; }
                    """),
            ];
            yield return
            [
                Case(
                    typeof(HeadlessDoNotParallelizeCodeFixProvider),
                    () => new HeadlessDoNotParallelizeCodeFixProvider(),
                    [new BreakdanceBlazorUsageAnalyzer()],
                    ReferenceSet.Headless,
                    LanguageVersion.Latest,
                    HeadlessClass("Alpha") + "\n" + HeadlessClass("Beta", includeUsing: false),
                    HeadlessClass("Gamma"),
                    HeadlessClass("Delta", includeUsing: false)),
            ];
            yield return
            [
                Case(
                    typeof(HeadlessReplaceSyncSetupCodeFixProvider),
                    () => new HeadlessReplaceSyncSetupCodeFixProvider(),
                    [new BreakdanceBlazorUsageAnalyzer()],
                    ReferenceSet.Headless,
                    LanguageVersion.Latest,
                    SyncClass("Alpha") + "\n" + SyncClass("Beta", includeUsing: false),
                    SyncClass("Gamma"),
                    SyncClass("Delta", includeUsing: false)),
            ];
            yield return
            [
                Case(
                    typeof(HeadlessAddAsyncSetupCodeFixProvider),
                    () => new HeadlessAddAsyncSetupCodeFixProvider(),
                    [new BreakdanceBlazorUsageAnalyzer()],
                    ReferenceSet.Headless,
                    LanguageVersion.Latest,
                    MissingSetupClass("Alpha") + "\n" + MissingSetupClass("Beta", includeUsing: false),
                    MissingSetupClass("Gamma"),
                    MissingSetupClass("Delta", includeUsing: false)),
            ];
            yield return
            [
                Case(
                    typeof(HeadlessRemoveCircuitAssertionsCodeFixProvider),
                    () => new HeadlessRemoveCircuitAssertionsCodeFixProvider(),
                    [new BreakdanceBlazorUsageAnalyzer()],
                    ReferenceSet.Headless,
                    LanguageVersion.Latest,
                    CircuitClass("Alpha", 2),
                    CircuitClass("Gamma", 1),
                    CircuitClass("Delta", 1, includeUsing: false)),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceLanguageVersionCodeFixProvider),
                    () => new BreakdanceLanguageVersionCodeFixProvider(),
                    [new BreakdanceLanguageVersionAnalyzer()],
                    ReferenceSet.Assemblies,
                    LanguageVersion.CSharp7_3,
                    "public class Alpha { }\npublic class Beta { }",
                    "public class Gamma { }",
                    "public class Delta { }"),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceTestAssemblyCodeFixProvider),
                    () => new BreakdanceTestAssemblyCodeFixProvider(),
                    [new BreakdanceTestAssemblyAnalyzer()],
                    ReferenceSet.Assemblies,
                    LanguageVersion.Latest,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    [assembly: BreakdanceTestAssembly]
                    [assembly: BreakdanceTestAssembly]
                    """,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    [assembly: BreakdanceTestAssembly]
                    """,
                    """
                    using CloudNimble.Breakdance.Assemblies;
                    [assembly: BreakdanceTestAssembly]
                    """),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceResponseSnapshotCodeFixProvider),
                    () => new BreakdanceResponseSnapshotCodeFixProvider(),
                    [],
                    ReferenceSet.Assemblies,
                    LanguageVersion.Latest,
                    """
                    using CloudNimble.Breakdance.Assemblies.Http;
                    public class Alpha { public string A() => new TestCacheDelegatingHandlerBase("a").ResponseFilesPath; public object B() => new TestCacheReadDelegatingHandler("b"); }
                    """,
                    """
                    using CloudNimble.Breakdance.Assemblies.Http;
                    public class Gamma { public object C() => new TestCacheWriteDelegatingHandler("c"); }
                    """,
                    """
                    using CloudNimble.Breakdance.Assemblies.Http;
                    public class Delta { public object D() => new TestCacheReadDelegatingHandler("d"); }
                    """),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceTestContextPropertyCodeFixProvider),
                    () => new BreakdanceTestContextPropertyCodeFixProvider(),
                    [new BreakdanceTestContextAnalyzer()],
                    ReferenceSet.MSTestBase,
                    LanguageVersion.Latest,
                    """
                    using Microsoft.VisualStudio.TestTools.UnitTesting;
                    using CloudNimble.Breakdance.Assemblies;
                    public class Alpha : BreakdanceTestBase { public TestContext TestContext { get; set; } public string A() => TestContext.TestName; public string B() => this.TestContext.TestName; }
                    public class Beta : BreakdanceTestBase { public TestContext TestContext { get; set; } public string C() => TestContext.TestName; }
                    """,
                    """
                    using Microsoft.VisualStudio.TestTools.UnitTesting;
                    using CloudNimble.Breakdance.Assemblies;
                    public class Gamma : BreakdanceTestBase { public TestContext TestContext { get; set; } public string D() => TestContext.TestName; }
                    """,
                    """
                    using Microsoft.VisualStudio.TestTools.UnitTesting;
                    using CloudNimble.Breakdance.Assemblies;
                    public class Delta : BreakdanceTestBase { public TestContext TestContext { get; set; } public string E() => TestContext.TestName; }
                    """),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceTestContextInstanceCodeFixProvider),
                    () => new BreakdanceTestContextInstanceCodeFixProvider(),
                    [new BreakdanceTestContextAnalyzer()],
                    ReferenceSet.MSTestBase,
                    LanguageVersion.Latest,
                    """
                    using Microsoft.VisualStudio.TestTools.UnitTesting;
                    public class Alpha { public void T() { TestContext.WriteLine("a"); TestContext.WriteLine("b"); } }
                    """,
                    """
                    using Microsoft.VisualStudio.TestTools.UnitTesting;
                    public class Gamma { public void T() { TestContext.WriteLine("c"); } }
                    """,
                    """
                    using Microsoft.VisualStudio.TestTools.UnitTesting;
                    public class Delta { public void T() { TestContext.WriteLine("d"); } }
                    """),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceTestableHttpServerAsyncCodeFixProvider),
                    () => new BreakdanceTestableHttpServerAsyncCodeFixProvider(),
                    [],
                    ReferenceSet.Assemblies,
                    LanguageVersion.Latest,
                    ServerStub + """
                    public class Alpha
                    {
                        public async System.Threading.Tasks.Task A()
                        {
                            CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer();
                            CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer(null);
                        }
                    }
                    """,
                    """
                    public class Gamma
                    {
                        public async System.Threading.Tasks.Task C() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    }
                    """,
                    ServerStub + """
                    public class Delta
                    {
                        public async System.Threading.Tasks.Task D() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    }
                    """),
            ];
            yield return
            [
                Case(
                    typeof(BreakdanceTestableHttpServerSyncCodeFixProvider),
                    () => new BreakdanceTestableHttpServerSyncCodeFixProvider(),
                    [new BreakdanceTestableHttpServerAnalyzer()],
                    ReferenceSet.Assemblies,
                    LanguageVersion.Latest,
                    ServerStub + """
                    public class Alpha
                    {
                        public void A() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer(); }
                        public void B() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer(null); }
                    }
                    """,
                    """
                    using System.Threading.Tasks;
                    public class Gamma
                    {
                        public void C() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    }
                    """,
                    ServerStub + """
                    public class Delta
                    {
                        public void D() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    }
                    """),
            ];
        }

        /// <summary>
        /// Builds one row.
        /// </summary>
        private static CodeFixCase Case(
            Type providerType,
            Func<CodeFixProvider> createProvider,
            DiagnosticAnalyzer[] analyzers,
            ReferenceSet references,
            LanguageVersion languageVersion,
            string two,
            string one,
            string other) =>
            new()
            {
                ProviderType = providerType,
                CreateProvider = createProvider,
                Analyzers = analyzers,
                References = references,
                LanguageVersion = languageVersion,
                Two = two,
                One = one,
                Other = other,
            };

        /// <summary>
        /// A Headless test class that calls <c>TestSetupAsync</c> and has no <c>[DoNotParallelize]</c>.
        /// </summary>
        private static string HeadlessClass(string name, bool includeUsing = true) => $$"""
            {{(includeUsing ? "using Microsoft.VisualStudio.TestTools.UnitTesting;\n" : "")}}[TestClass]
            public class {{name}} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
            {
                [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                [TestMethod] public void T() { }
            }
            """;

        /// <summary>
        /// A Headless test class whose setup calls the synchronous method.
        /// </summary>
        private static string SyncClass(string name, bool includeUsing = true) => $$"""
            {{(includeUsing ? "using Microsoft.VisualStudio.TestTools.UnitTesting;\n" : "")}}[TestClass]
            [DoNotParallelize]
            public class {{name}} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
            {
                [TestInitialize] public void Setup() => TestSetup();
                [TestMethod] public void T() { }
            }
            """;

        /// <summary>
        /// A Headless test class with no setup call.
        /// </summary>
        private static string MissingSetupClass(string name, bool includeUsing = true) => $$"""
            {{(includeUsing ? "using Microsoft.VisualStudio.TestTools.UnitTesting;\n" : "")}}[TestClass]
            [DoNotParallelize]
            public class {{name}} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
            {
                [TestMethod] public void T() { }
            }
            """;

        /// <summary>
        /// A WebAssembly Headless test class with <paramref name="calls"/> Circuit assertions.
        /// </summary>
        private static string CircuitClass(string name, int calls, bool includeUsing = true)
        {
            var body = string.Join(" ", Enumerable.Repeat("Circuit.ShouldHaveOpened();", calls));
            var usingLine = includeUsing ? "using Microsoft.VisualStudio.TestTools.UnitTesting;\n" : "";
            return $$"""
                {{usingLine}}[TestClass]
                [DoNotParallelize]
                public class {{name}} : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public {{name}}() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void T() { {{body}} }
                }
                """;
        }

        /// <summary>
        /// Fails when <paramref name="project"/> does not compile, including source the test-context generator adds.
        /// </summary>
        /// <param name="project">The project.</param>
        private static async Task CompilesAsync(Project project)
        {
            var compilation = await project.GetCompilationAsync().ConfigureAwait(false);
            var compiled = compilation!;
            if (compilation!.GetTypeByMetadataName("Microsoft.VisualStudio.TestTools.UnitTesting.TestContext") is not null)
            {
                var driver = CSharpGeneratorDriver.Create(
                    [new BreakdanceTestContextGenerator().AsSourceGenerator()],
                    parseOptions: (CSharpParseOptions)project.ParseOptions!);
                driver.RunGeneratorsAndUpdateCompilation(compilation, out compiled, out _);
            }

            compiled.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Id != "CS8192")
                .Select(diagnostic => diagnostic.ToString())
                .Should().BeEmpty();
        }

        /// <summary>
        /// Builds the two-project solution for <paramref name="codeFix"/>.
        /// </summary>
        /// <param name="codeFix">The row.</param>
        /// <returns>The workspace. The caller disposes it.</returns>
        private static AdhocWorkspace CreateWorkspace(CodeFixCase codeFix)
        {
            var workspace = new AdhocWorkspace();
            var consumer = AddProject(workspace, "Consumer", codeFix.References, codeFix.LanguageVersion);
            var other = AddProject(workspace, "Other", codeFix.References, codeFix.LanguageVersion);
            var quiet = codeFix.References == ReferenceSet.Headless ? HeadlessStubs : Untouched;
            AddDocument(workspace, consumer, "Two.cs", codeFix.Two, "0Two.cs");
            AddDocument(workspace, consumer, "One.cs", codeFix.One, "1One.cs");
            AddDocument(workspace, consumer, "Quiet.cs", quiet, "2Quiet.cs");
            var otherSource = codeFix.References == ReferenceSet.Headless ? HeadlessStubs + "\n" + codeFix.Other : codeFix.Other;
            AddDocument(workspace, other, "Other.cs", otherSource, "Other.cs");
            return workspace;
        }

        /// <summary>
        /// Compiler and analyzer diagnostics for <paramref name="project"/>.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <param name="analyzers">The analyzers.</param>
        /// <returns>The diagnostics.</returns>
        private static async Task<IReadOnlyList<Diagnostic>> DiagnosticsAsync(Project project, DiagnosticAnalyzer[] analyzers)
        {
            var compilation = await project.GetCompilationAsync().ConfigureAwait(false);
            var compiler = compilation!.GetDiagnostics();
            if (analyzers.Length == 0)
            {
                return compiler;
            }

            var analyzed = await compilation.WithAnalyzers(analyzers.ToImmutableArray(), project.AnalyzerOptions).GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
            return compiler.Concat(analyzed).ToList();
        }

        /// <summary>
        /// Whether <paramref name="documentId"/> is inside <paramref name="scope"/> when Fix All starts at <paramref name="trigger"/>.
        /// </summary>
        private static bool InScope(Solution solution, Document trigger, FixAllScope scope, DocumentId documentId)
        {
            var document = solution.GetDocument(documentId);
            if (document is null)
            {
                return false;
            }

            return scope switch
            {
                FixAllScope.Document => document.Project.Id == trigger.Project.Id,
                FixAllScope.Project => document.Project.Id == trigger.Project.Id,
                _ => true,
            };
        }

        /// <summary>
        /// The references for <paramref name="references"/>.
        /// </summary>
        /// <param name="references">Which set.</param>
        /// <returns>The metadata references.</returns>
        private static IReadOnlyList<MetadataReference> MetadataReferences(ReferenceSet references)
        {
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            var libraries = new List<string> { typeof(BreakdanceBaselineAttribute).Assembly.Location };
            if (references != ReferenceSet.Assemblies)
            {
                libraries.Add(typeof(TestClassAttribute).Assembly.Location);
            }

            if (references == ReferenceSet.MSTestBase)
            {
                libraries.Add(typeof(TestContext).Assembly.Location);
                libraries.Add(typeof(BreakdanceMSTestBase).Assembly.Location);
            }

            return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Concat(libraries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path))
                .ToList();
        }

        /// <summary>
        /// The text of every document in <paramref name="solution"/>.
        /// </summary>
        /// <param name="solution">The solution.</param>
        /// <returns>The document id and its text.</returns>
        private static async Task<Dictionary<DocumentId, string>> TextsAsync(Solution solution)
        {
            var texts = new Dictionary<DocumentId, string>();
            foreach (var document in solution.Projects.SelectMany(project => project.Documents))
            {
                texts[document.Id] = (await document.GetTextAsync().ConfigureAwait(false)).ToString();
            }

            return texts;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// One code fix and the sources that give it two diagnostics in one document, one in another, and one in a second project.
        /// </summary>
        public sealed class CodeFixCase
        {

            /// <summary>Gets or sets the analyzers that report the fix's diagnostics.</summary>
            public DiagnosticAnalyzer[] Analyzers { get; set; } = [];

            /// <summary>Gets or sets the factory for a fresh provider. A provider keeps state from a previous scope.</summary>
            public Func<CodeFixProvider> CreateProvider { get; set; } = null!;

            /// <summary>Gets or sets the C# version both projects compile with.</summary>
            public LanguageVersion LanguageVersion { get; set; }

            /// <summary>Gets or sets the source of the document that has one diagnostic.</summary>
            public string One { get; set; } = "";

            /// <summary>Gets or sets the source of the second project's document.</summary>
            public string Other { get; set; } = "";

            /// <summary>Gets or sets the exported code fix type.</summary>
            public Type ProviderType { get; set; } = null!;

            /// <summary>Gets or sets the references both projects need.</summary>
            public ReferenceSet References { get; set; }

            /// <summary>Gets or sets the source of the document that has two diagnostics.</summary>
            public string Two { get; set; } = "";

            /// <inheritdoc />
            public override string ToString() => ProviderType.Name;

        }

        /// <summary>
        /// Which assemblies a row's projects reference.
        /// </summary>
        public enum ReferenceSet
        {

            /// <summary>Breakdance.Assemblies.</summary>
            Assemblies,

            /// <summary>Breakdance.Assemblies, MSTest, and the Headless stubs compiled beside the tests.</summary>
            Headless,

            /// <summary>Breakdance.Assemblies, MSTest, and Breakdance.Extensions.MSTest2.</summary>
            MSTestBase,

        }

        #endregion

    }

}
