using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Extensions.MSTest2;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Runs every exported Breakdance code fix through <see cref="BreakdanceRoslynTestBase.CreateCodeFixTest{TAnalyzer, TCodeFix}"/>.
    /// </summary>
    /// <remarks>
    /// Each test has two diagnostics in the first file, one in a second file, and one in a second project. The quiet file has
    /// none. <c>RunAsync</c> applies the fixes one at a time and as Fix All at Document, Project, and Solution scope, on both
    /// the compiler host and the IDE host.
    /// </remarks>
    [TestClass]
    public class CodeFixFixAllTests : BreakdanceRoslynTestBase
    {

        #region Fields

        private const string CurrentTestContextStubSource = """
            global using static CurrentTestContextStub;

            public static class CurrentTestContextStub
            {
                public static Microsoft.VisualStudio.TestTools.UnitTesting.TestContext CurrentTestContext => null;
            }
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

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds the assemblies the code under test looks for.
        /// </summary>
        /// <returns>The shared framework and those assemblies.</returns>
        public override IEnumerable<MetadataReference> GetReferences()
        {
            return base.GetReferences()
                .Append(MetadataReference.CreateFromFile(typeof(BreakdanceTestBase).Assembly.Location))
                .Append(MetadataReference.CreateFromFile(typeof(BreakdanceMSTestBase).Assembly.Location))
                .Append(MetadataReference.CreateFromFile(typeof(TestClassAttribute).Assembly.Location))
                .Append(MetadataReference.CreateFromFile(typeof(TestContext).Assembly.Location));
        }

        /// <summary>
        /// Fails when an exported code fix has no test in this class.
        /// </summary>
        [TestMethod]
        public void EveryExportedCodeFix_HasAFixAllTest()
        {
            var exported = typeof(BreakdancePartialClassCodeFixProvider).Assembly.GetTypes()
                .Where(type => type.GetCustomAttributes(typeof(ExportCodeFixProviderAttribute), inherit: false).Any())
                .Select(type => type.Name)
                .OrderBy(name => name);
            var covered = new[]
            {
                nameof(BreakdanceLanguageVersionCodeFixProvider),
                nameof(BreakdanceManifestGeneratorCodeFixProvider),
                nameof(BreakdanceMSTestBaseCodeFixProvider),
                nameof(BreakdancePartialClassCodeFixProvider),
                nameof(BreakdanceResponseSnapshotCodeFixProvider),
                nameof(BreakdanceTestAssemblyCodeFixProvider),
                nameof(BreakdanceTestContextInstanceCodeFixProvider),
                nameof(BreakdanceTestContextPropertyCodeFixProvider),
                nameof(BreakdanceTestableHttpServerAsyncCodeFixProvider),
                nameof(BreakdanceTestableHttpServerSyncCodeFixProvider),
                nameof(HeadlessAddAsyncSetupCodeFixProvider),
                nameof(HeadlessDoNotParallelizeCodeFixProvider),
                nameof(HeadlessRemoveCircuitAssertionsCodeFixProvider),
                nameof(HeadlessReplaceSyncSetupCodeFixProvider),
            };
            covered.Should().BeEquivalentTo(exported);
        }

        /// <summary>
        /// BREAK1102 adds <c>partial</c> to every non-partial class that has a baseline method.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break1102_AddsPartial()
        {
            var test = CreateCodeFixTest<BreakdanceBaselineAnalyzer, BreakdancePartialClassCodeFixProvider>(
                """
                using CloudNimble.Breakdance.Assemblies;
                public class {|#0:Alpha|} { [BreakdanceBaseline] public void Write(string projectPath) { } }
                public class {|#1:Beta|} { [BreakdanceBaseline] public void Write(string projectPath) { } }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public partial class Alpha { [BreakdanceBaseline] public void Write(string projectPath) { } }
                public partial class Beta { [BreakdanceBaseline] public void Write(string projectPath) { } }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial).WithLocation(0).WithArguments("Alpha"),
                new DiagnosticResult(BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial).WithLocation(1).WithArguments("Beta"));
            CodeFixFixAllSources.AddPair(
                test,
                """
                using CloudNimble.Breakdance.Assemblies;
                public class {|#2:Gamma|} { [BreakdanceBaseline] public void Write(string projectPath) { } }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public partial class Gamma { [BreakdanceBaseline] public void Write(string projectPath) { } }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public class {|#3:Delta|} { [BreakdanceBaseline] public void Write(string projectPath) { } }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public partial class Delta { [BreakdanceBaseline] public void Write(string projectPath) { } }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial).WithLocation(2).WithArguments("Gamma"),
                new DiagnosticResult(BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial).WithLocation(3).WithArguments("Delta"));
            test.CodeFixTestBehaviors |= CodeFixTestBehaviors.SkipLocalDiagnosticCheck;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK7000 replaces every manifest-generator attribute, including when the IDE host supplies no compiler diagnostics.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break7000_ReplacesTheAttribute()
        {
            var test = CreateCodeFixTest<BreakdanceManifestGeneratorCodeFixProvider>(
                """
                using CloudNimble.Breakdance.Assemblies;
                public static class Alpha { [{|#0:BreakdanceManifestGenerator|}] public static void Write() { } [{|#1:BreakdanceManifestGenerator|}] public static void WriteToo() { } }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public static class Alpha { [BreakdanceBaseline] public static void Write() { } [BreakdanceBaseline] public static void WriteToo() { } }
                """,
                new DiagnosticResult("BREAK7000", DiagnosticSeverity.Warning).WithLocation(0),
                new DiagnosticResult("BREAK7000", DiagnosticSeverity.Warning).WithLocation(1));
            CodeFixFixAllSources.AddPair(
                test,
                """
                using CloudNimble.Breakdance.Assemblies;
                public static class Gamma { [{|#2:BreakdanceManifestGenerator|}] public static void Write() { } }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public static class Gamma { [BreakdanceBaseline] public static void Write() { } }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public static class Delta { [{|#3:BreakdanceManifestGenerator|}] public static void Write() { } }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public static class Delta { [BreakdanceBaseline] public static void Write() { } }
                """,
                new DiagnosticResult("BREAK7000", DiagnosticSeverity.Warning).WithLocation(2),
                new DiagnosticResult("BREAK7000", DiagnosticSeverity.Warning).WithLocation(3));
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK7001 moves each class off <c>BreakdanceMSTestBase</c> and rewrites its <c>TestContext</c> reads.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break7001_MovesClassesOffBreakdanceMSTestBase()
        {
            var test = CreateCodeFixTest<BreakdanceMSTestBaseAnalyzer, BreakdanceMSTestBaseCodeFixProvider>(
                """
                using CloudNimble.Breakdance.Extensions.MSTest2;
                public class Alpha : {|#0:BreakdanceMSTestBase|} { public string A() => TestContext.TestName; }
                public class Beta : {|#1:BreakdanceMSTestBase|} { public string B() => TestContext.TestName; }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public class Alpha : BreakdanceTestBase { public string A() => CurrentTestContext.TestName; }
                public class Beta : BreakdanceTestBase { public string B() => CurrentTestContext.TestName; }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.LegacyMSTestBase).WithLocation(0).WithArguments("Alpha"),
                new DiagnosticResult(BreakdanceDiagnostics.LegacyMSTestBase).WithLocation(1).WithArguments("Beta"));
            CodeFixFixAllSources.AddPair(
                test,
                """
                using CloudNimble.Breakdance.Extensions.MSTest2;
                public class Gamma : {|#2:BreakdanceMSTestBase|} { public string C() => TestContext.TestName; }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public class Gamma : BreakdanceTestBase { public string C() => CurrentTestContext.TestName; }
                """,
                """
                using CloudNimble.Breakdance.Extensions.MSTest2;
                public class Delta : {|#3:BreakdanceMSTestBase|} { public string D() => TestContext.TestName; }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public class Delta : BreakdanceTestBase { public string D() => CurrentTestContext.TestName; }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.LegacyMSTestBase).WithLocation(2).WithArguments("Gamma"),
                new DiagnosticResult(BreakdanceDiagnostics.LegacyMSTestBase).WithLocation(3).WithArguments("Delta"));
            test.TestState.Sources.Add(CurrentTestContextStubSource);
            test.FixedState.Sources.Add(CurrentTestContextStubSource);
            test.TestState.AdditionalProjects["Other"].Sources.Add(CurrentTestContextStubSource);
            test.FixedState.AdditionalProjects["Other"].Sources.Add(CurrentTestContextStubSource);
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK7003 renames the obsolete response-cache handlers.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break7003_RenamesTheHandlers()
        {
            var test = CreateCodeFixTest<BreakdanceResponseSnapshotCodeFixProvider>(
                """
                using CloudNimble.Breakdance.Assemblies.Http;
                public class Alpha { public string A() => {|#0:new TestCacheDelegatingHandlerBase("a").ResponseFilesPath|}; public object B() => new {|#1:TestCacheReadDelegatingHandler|}("b"); }
                """,
                """
                using CloudNimble.Breakdance.Assemblies.Http;
                public class Alpha { public string A() => new ResponseSnapshotHandlerBase("a").ResponseSnapshotsPath; public object B() => new ResponseSnapshotReplayHandler("b"); }
                """,
                new DiagnosticResult("BREAK7003", DiagnosticSeverity.Warning).WithLocation(0),
                new DiagnosticResult("BREAK7003", DiagnosticSeverity.Warning).WithLocation(1),
                new DiagnosticResult("BREAK7003", DiagnosticSeverity.Warning).WithSpan(2, 47, 2, 77));
            CodeFixFixAllSources.AddPair(
                test,
                """
                using CloudNimble.Breakdance.Assemblies.Http;
                public class Gamma { public object C() => new {|#2:TestCacheWriteDelegatingHandler|}("c"); }
                """,
                """
                using CloudNimble.Breakdance.Assemblies.Http;
                public class Gamma { public object C() => new ResponseSnapshotCaptureHandler("c"); }
                """,
                """
                using CloudNimble.Breakdance.Assemblies.Http;
                public class Delta { public object D() => new {|#3:TestCacheReadDelegatingHandler|}("d"); }
                """,
                """
                using CloudNimble.Breakdance.Assemblies.Http;
                public class Delta { public object D() => new ResponseSnapshotReplayHandler("d"); }
                """,
                new DiagnosticResult("BREAK7003", DiagnosticSeverity.Warning).WithLocation(2),
                new DiagnosticResult("BREAK7003", DiagnosticSeverity.Warning).WithLocation(3));
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK7002 removes every source attribute of that type.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break7002_RemovesTheSourceAttribute()
        {
            var test = CreateCodeFixTest<BreakdanceTestAssemblyAnalyzer, BreakdanceTestAssemblyCodeFixProvider>(
                """
                using CloudNimble.Breakdance.Assemblies;
                [assembly: {|#0:BreakdanceTestAssembly|}]
                """,
                "",
                new DiagnosticResult("BREAK7002", DiagnosticSeverity.Error).WithLocation(0));
            CodeFixFixAllSources.AddPair(
                test,
                """
                using CloudNimble.Breakdance.Assemblies;
                public class Gamma { }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                public class Gamma { }
                """,
                """
                using CloudNimble.Breakdance.Assemblies;
                [assembly: {|#1:BreakdanceTestAssembly|}]
                """,
                "",
                new DiagnosticResult("BREAK7002", DiagnosticSeverity.Error).WithLocation(1));
            test.TestBehaviors |= TestBehaviors.SkipSuppressionCheck;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK0400 raises the project's language version. The source text does not change.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break0400_RaisesTheLanguageVersion()
        {
            const string source = "{|#0:namespace|} App { class C { } }";
            var test = CreateCodeFixTest<BreakdanceLanguageVersionAnalyzer, BreakdanceLanguageVersionCodeFixProvider>(
                source,
                source,
                new DiagnosticResult(BreakdanceDiagnostics.LanguageVersionTooLow).WithLocation(0).WithArguments("12.0", 14));
            test.SetLanguageVersion(LanguageVersion.CSharp12);
            test.NumberOfIncrementalIterations = 1;
            test.NumberOfFixAllIterations = 1;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK5400 removes a redeclared TestContext property and rewrites its reads.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break5400_RemovesTheTestContextProperty()
        {
            var test = CreateCodeFixTest<BreakdanceTestContextAnalyzer, BreakdanceTestContextPropertyCodeFixProvider>(
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;
                public class Alpha : BreakdanceTestBase { public TestContext {|#0:TestContext|} { get; set; } public string A() => TestContext.TestName; }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;
                public class Alpha : BreakdanceTestBase { public string A() => CurrentTestContext.TestName; }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.TestContextProperty).WithLocation(0).WithArguments("Alpha"));
            CodeFixFixAllSources.AddPair(
                test,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;
                public class Gamma : BreakdanceTestBase { public TestContext {|#1:TestContext|} { get; set; } public string C() => TestContext.TestName; }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;
                public class Gamma : BreakdanceTestBase { public string C() => CurrentTestContext.TestName; }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;
                public class Delta : BreakdanceTestBase { public TestContext {|#2:TestContext|} { get; set; } public string D() => TestContext.TestName; }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;
                public class Delta : BreakdanceTestBase { public string D() => CurrentTestContext.TestName; }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.TestContextProperty).WithLocation(1).WithArguments("Gamma"),
                new DiagnosticResult(BreakdanceDiagnostics.TestContextProperty).WithLocation(2).WithArguments("Delta"));
            test.TestState.Sources.Add(CurrentTestContextStubSource);
            test.FixedState.Sources.Add(CurrentTestContextStubSource);
            test.TestState.AdditionalProjects["Other"].Sources.Add(CurrentTestContextStubSource);
            test.FixedState.AdditionalProjects["Other"].Sources.Add(CurrentTestContextStubSource);
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK5401 rewrites TestContext instance calls to CurrentTestContext.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break5401_RewritesTheInstanceCall()
        {
            var test = CreateCodeFixTest<BreakdanceTestContextAnalyzer, BreakdanceTestContextInstanceCodeFixProvider>(
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                public class Alpha { public void T() { {|#0:TestContext.WriteLine|}("a"); } }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                public class Alpha { public void T() { CurrentTestContext.WriteLine("a"); } }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.TestContextInstanceAccess).WithLocation(0).WithArguments("TestContext.WriteLine"));
            CodeFixFixAllSources.AddPair(
                test,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                public class Gamma { public void T() { {|#1:TestContext.WriteLine|}("c"); } }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                public class Gamma { public void T() { CurrentTestContext.WriteLine("c"); } }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                public class Delta { public void T() { {|#2:TestContext.WriteLine|}("d"); } }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                public class Delta { public void T() { CurrentTestContext.WriteLine("d"); } }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.TestContextInstanceAccess).WithLocation(1).WithArguments("TestContext.WriteLine"),
                new DiagnosticResult(BreakdanceDiagnostics.TestContextInstanceAccess).WithLocation(2).WithArguments("TestContext.WriteLine"));
            test.TestState.Sources.Add(CurrentTestContextStubSource);
            test.FixedState.Sources.Add(CurrentTestContextStubSource);
            test.TestState.AdditionalProjects["Other"].Sources.Add(CurrentTestContextStubSource);
            test.FixedState.AdditionalProjects["Other"].Sources.Add(CurrentTestContextStubSource);
            test.CompilerDiagnostics = CompilerDiagnostics.None;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK5100 adds <c>[DoNotParallelize]</c> to a Headless test class.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break5100_AddsDoNotParallelize()
        {
            var test = CreateCodeFixTest<BreakdanceBlazorUsageAnalyzer, HeadlessDoNotParallelizeCodeFixProvider>(
                CodeFixFixAllSources.Headless(0, "Alpha", parallel: false),
                CodeFixFixAllSources.HeadlessFixed("Alpha", parallel: true),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessMissingDoNotParallelize).WithLocation(0).WithArguments("Alpha"));
            CodeFixFixAllSources.AddHeadlessSources(test);
            CodeFixFixAllSources.AddPair(
                test,
                CodeFixFixAllSources.Headless(1, "Gamma", parallel: false),
                CodeFixFixAllSources.HeadlessFixed("Gamma", parallel: true),
                CodeFixFixAllSources.Headless(2, "Delta", parallel: false),
                CodeFixFixAllSources.HeadlessFixed("Delta", parallel: true),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessMissingDoNotParallelize).WithLocation(1).WithArguments("Gamma"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessMissingDoNotParallelize).WithLocation(2).WithArguments("Delta"));
            test.TestState.AdditionalProjects["Other"].Sources.Add(CodeFixFixAllSources.HeadlessStubs);
            test.FixedState.AdditionalProjects["Other"].Sources.Add(CodeFixFixAllSources.HeadlessStubs);
            test.CodeFixTestBehaviors |= CodeFixTestBehaviors.SkipLocalDiagnosticCheck;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK5101 replaces a synchronous Headless setup call.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break5101_ReplacesSyncSetup()
        {
            var test = CreateCodeFixTest<BreakdanceBlazorUsageAnalyzer, HeadlessReplaceSyncSetupCodeFixProvider>(
                CodeFixFixAllSources.SyncHeadless(0, "Alpha"),
                CodeFixFixAllSources.SyncHeadlessFixed("Alpha"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessSyncSetup).WithLocation(0).WithArguments("Alpha", "TestSetup", "TestSetupAsync"));
            CodeFixFixAllSources.AddHeadlessSources(test);
            CodeFixFixAllSources.AddPair(
                test,
                CodeFixFixAllSources.SyncHeadless(1, "Gamma"),
                CodeFixFixAllSources.SyncHeadlessFixed("Gamma"),
                CodeFixFixAllSources.SyncHeadless(2, "Delta"),
                CodeFixFixAllSources.SyncHeadlessFixed("Delta"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessSyncSetup).WithLocation(1).WithArguments("Gamma", "TestSetup", "TestSetupAsync"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessSyncSetup).WithLocation(2).WithArguments("Delta", "TestSetup", "TestSetupAsync"));
            test.TestState.AdditionalProjects["Other"].Sources.Add(CodeFixFixAllSources.HeadlessStubs);
            test.FixedState.AdditionalProjects["Other"].Sources.Add(CodeFixFixAllSources.HeadlessStubs);
            test.CodeFixTestBehaviors |= CodeFixTestBehaviors.SkipLocalDiagnosticCheck;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK5102 adds an async setup that calls TestSetupAsync.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break5102_AddsAsyncSetup()
        {
            var test = CreateCodeFixTest<BreakdanceBlazorUsageAnalyzer, HeadlessAddAsyncSetupCodeFixProvider>(
                CodeFixFixAllSources.MissingSetup(0, "Alpha"),
                CodeFixFixAllSources.MissingSetupFixed("Alpha"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessMissingAsyncSetup).WithLocation(0).WithArguments("Alpha"));
            CodeFixFixAllSources.AddHeadlessSources(test);
            CodeFixFixAllSources.AddPair(
                test,
                CodeFixFixAllSources.MissingSetup(1, "Gamma"),
                CodeFixFixAllSources.MissingSetupFixed("Gamma"),
                CodeFixFixAllSources.MissingSetup(2, "Delta"),
                CodeFixFixAllSources.MissingSetupFixed("Delta"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessMissingAsyncSetup).WithLocation(1).WithArguments("Gamma"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessMissingAsyncSetup).WithLocation(2).WithArguments("Delta"));
            test.TestState.AdditionalProjects["Other"].Sources.Add(CodeFixFixAllSources.HeadlessStubs);
            test.FixedState.AdditionalProjects["Other"].Sources.Add(CodeFixFixAllSources.HeadlessStubs);
            test.CodeFixTestBehaviors |= CodeFixTestBehaviors.SkipLocalDiagnosticCheck;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK5105 removes Circuit assertions from a WebAssembly Headless test.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break5105_RemovesCircuitAssertions()
        {
            var test = CreateCodeFixTest<BreakdanceBlazorUsageAnalyzer, HeadlessRemoveCircuitAssertionsCodeFixProvider>(
                CodeFixFixAllSources.Circuit(0, "Alpha"),
                CodeFixFixAllSources.CircuitFixed("Alpha"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessCircuitOnWebAssembly).WithLocation(0).WithArguments("Alpha"));
            CodeFixFixAllSources.AddHeadlessSources(test);
            CodeFixFixAllSources.AddPair(
                test,
                CodeFixFixAllSources.Circuit(1, "Gamma"),
                CodeFixFixAllSources.CircuitFixed("Gamma"),
                CodeFixFixAllSources.Circuit(2, "Delta"),
                CodeFixFixAllSources.CircuitFixed("Delta"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessCircuitOnWebAssembly).WithLocation(1).WithArguments("Gamma"),
                new DiagnosticResult(BreakdanceDiagnostics.HeadlessCircuitOnWebAssembly).WithLocation(2).WithArguments("Delta"));
            test.TestState.AdditionalProjects["Other"].Sources.Add(CodeFixFixAllSources.HeadlessStubs);
            test.FixedState.AdditionalProjects["Other"].Sources.Add(CodeFixFixAllSources.HeadlessStubs);
            test.CodeFixTestBehaviors |= CodeFixTestBehaviors.SkipLocalDiagnosticCheck;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK7004 awaits the async helper when the caller is already async.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break7004_AwaitsTheAsyncHelper()
        {
            var test = CreateCodeFixTest<BreakdanceTestableHttpServerAsyncCodeFixProvider>(
                ServerStub + """
                public class Alpha
                {
                    public async System.Threading.Tasks.Task A()
                    {
                        {|#0:CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer()|};
                        {|#1:CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer(null)|};
                    }
                }
                """,
                ServerStub + """
                public class Alpha
                {
                    public async System.Threading.Tasks.Task A()
                    {
                        await CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServerAsync();
                        await CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServerAsync(null);
                    }
                }
                """,
                new DiagnosticResult("BREAK7004", DiagnosticSeverity.Warning).WithLocation(0),
                new DiagnosticResult("BREAK7004", DiagnosticSeverity.Warning).WithLocation(1));
            CodeFixFixAllSources.AddPair(
                test,
                """
                public class Gamma
                {
                    public async System.Threading.Tasks.Task C() { {|#2:CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer()|}; }
                }
                """,
                """
                public class Gamma
                {
                    public async System.Threading.Tasks.Task C() { await CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServerAsync(); }
                }
                """,
                ServerStub + """
                public class Delta
                {
                    public async System.Threading.Tasks.Task D() { {|#3:CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServer()|}; }
                }
                """,
                ServerStub + """
                public class Delta
                {
                    public async System.Threading.Tasks.Task D() { await CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServerAsync(); }
                }
                """,
                new DiagnosticResult("BREAK7004", DiagnosticSeverity.Warning).WithLocation(2),
                new DiagnosticResult("BREAK7004", DiagnosticSeverity.Warning).WithLocation(3));
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// BREAK7005 makes a synchronous caller async and awaits the helper.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Break7005_MakesTheCallerAsync()
        {
            var test = CreateCodeFixTest<BreakdanceTestableHttpServerAnalyzer, BreakdanceTestableHttpServerSyncCodeFixProvider>(
                ServerStub + """
                public class Alpha
                {
                    public void A() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.{|#0:GetTestableHttpServer|}(); }
                    public void B() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.{|#1:GetTestableHttpServer|}(null); }
                }
                """,
                ServerStub + """
                public class Alpha
                {
                    public async Task A() { await CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServerAsync(); }
                    public async Task B() { await CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServerAsync(null); }
                }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.TestableHttpServerSyncCaller).WithLocation(0).WithArguments("A"),
                new DiagnosticResult(BreakdanceDiagnostics.TestableHttpServerSyncCaller).WithLocation(1).WithArguments("B"));
            CodeFixFixAllSources.AddPair(
                test,
                """
                public class Gamma
                {
                    public void C() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.{|#2:GetTestableHttpServer|}(); }
                }
                """,
                """
                using System.Threading.Tasks;
                public class Gamma
                {
                    public async Task C() { await CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServerAsync(); }
                }
                """,
                ServerStub + """
                public class Delta
                {
                    public void D() { CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.{|#3:GetTestableHttpServer|}(); }
                }
                """,
                ServerStub + """
                public class Delta
                {
                    public async Task D() { await CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers.GetTestableHttpServerAsync(); }
                }
                """,
                new DiagnosticResult(BreakdanceDiagnostics.TestableHttpServerSyncCaller).WithLocation(2).WithArguments("C"),
                new DiagnosticResult(BreakdanceDiagnostics.TestableHttpServerSyncCaller).WithLocation(3).WithArguments("D"));
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        #endregion


    }

}
