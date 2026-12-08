using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies BREAK5100–BREAK5105 and the code fixes that apply to Headless test classes.
    /// </summary>
    [TestClass]
    public class BreakdanceBlazorUsageAnalyzerTests
    {

        #region Fields

        /// <summary>
        /// Stubs of the Headless public API, compiled with the code under test.
        /// </summary>
        private const string HeadlessStubs = """
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            namespace CloudNimble.Breakdance.AspNetCore.Headless
            {
                public class AspNetCoreHeadlessBreakdanceTestBase : CloudNimble.Breakdance.Assemblies.BreakdanceTestBase
                {
                }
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
                    public string Name { get; set; }
                    public CircuitAssertions Circuit { get; } = new CircuitAssertions();
                    public void UseClientAssembly<TClient>() { }
                    public void UseClientAssembly<TClient>(InteractiveMode mode) { }
                    public void UseRootComponent<TRoot>() { }
                }
                public class BlazorHeadlessBreakdanceTestBase<TRoot> : BlazorHeadlessBreakdanceTestBase
                {
                }
            }
            public class App { }
            public class Client { }
            """;

        /// <summary>
        /// Usings every test file needs once Headless stubs live in another document.
        /// </summary>
        private const string TestUsings = "using Microsoft.VisualStudio.TestTools.UnitTesting;\n";

        /// <summary>
        /// The shared runtime, MSTest and Breakdance.Assemblies, read once for every test.
        /// </summary>
        /// <remarks>
        /// A <see cref="MetadataReference"/> is immutable and Roslyn caches the symbols it reads per reference, so sharing one
        /// set saves each test from reading about 200 assemblies again.
        /// </remarks>
        private static readonly Lazy<MetadataReference[]> References = new(() =>
        {
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            Type[] libraries = [typeof(TestClassAttribute), typeof(BreakdanceTestBase)];
            return [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Concat(libraries.Select(type => type.Assembly.Location))
                .Select(path => MetadataReference.CreateFromFile(path))];
        });

        #endregion

        #region Public Methods

        [TestMethod]
        public void CodeFixes_ExposeFixAllProviders()
        {
            new HeadlessDoNotParallelizeCodeFixProvider().GetFixAllProvider().Should().NotBeNull();
            new HeadlessReplaceSyncSetupCodeFixProvider().GetFixAllProvider().Should().NotBeNull();
            new HeadlessAddAsyncSetupCodeFixProvider().GetFixAllProvider().Should().NotBeNull();
            new HeadlessRemoveCircuitAssertionsCodeFixProvider().GetFixAllProvider().Should().NotBeNull();
        }

        [TestMethod]
        public async Task Analyze_WithoutHeadlessTypes_ReportsNothing()
        {
            (await AnalyzeAsync("public class HomeTests { }", includeStubs: false)).Should().BeEmpty();
        }

        [TestMethod]
        public async Task Analyze_AbstractHeadlessClass_ReportsNothing()
        {
            (await AnalyzeAsync("""
                [TestClass]
                public abstract class HeadlessTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestMethod] public void T() { }
                }
                """)).Should().BeEmpty();
        }

        [TestMethod]
        public async Task Analyze_HeadlessClassWithoutTests_ReportsNothing()
        {
            (await AnalyzeAsync("public class Helper : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase { }"))
                .Should().BeEmpty();
        }

        [TestMethod]
        public async Task Analyze_SetupOnAbstractBase_DoesNotReportBreak5102()
        {
            (await AnalyzeAsync("""
                public abstract class HeadlessTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                }
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : HeadlessTests
                {
                    [TestMethod] public void Home() { }
                }
                """)).Should().BeEmpty();
        }

        [TestMethod]
        public async Task Analyze_SetupOnAbstractBaseWithoutDoNotParallelize_ReportsBreak5100()
        {
            var diagnostics = await AnalyzeAsync("""
                public abstract class HeadlessTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                }
                [TestClass]
                public class HomeTests : HeadlessTests
                {
                    [TestMethod] public void Home() { }
                }
                """);

            diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "BREAK5100");
            diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "BREAK5102");
        }

        [TestMethod]
        public async Task Analyze_WellFormedAspNetCoreHeadless_ReportsNothing()
        {
            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestCleanup] public System.Threading.Tasks.Task TearDownAsync() => TestTearDownAsync();
                    [TestMethod] public void Home() { }
                }
                """)).Should().BeEmpty();
        }

        [TestMethod]
        public async Task Analyze_MissingDoNotParallelize_ReportsBreak5100()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """);

            diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "BREAK5100")
                .Which.GetMessage().Should().Contain("HomeTests").And.Contain("[DoNotParallelize]");
        }

        [TestMethod]
        public async Task Analyze_DoNotParallelizeOnBaseClass_ReportsNothingFor5100()
        {
            (await AnalyzeAsync("""
                [DoNotParallelize]
                public abstract class HeadlessTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                }
                [TestClass]
                public class HomeTests : HeadlessTests
                {
                    [TestMethod] public void Home() { }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5100");
        }

        [TestMethod]
        public async Task Analyze_DoNotParallelizeOnAssembly_ReportsNothingFor5100()
        {
            (await AnalyzeAsync("""
                [assembly: DoNotParallelize]
                [TestClass]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5100");
        }

        [TestMethod]
        public async Task Analyze_XunitFact_DoesNotReportBreak5100()
        {
            (await AnalyzeAsync("""
                namespace Xunit { public class FactAttribute : System.Attribute { } }
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [Xunit.Fact] public void Home() { }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5100");
        }

        [TestMethod]
        public async Task Analyze_NunitAndTunitTests_AreTestClasses()
        {
            var nunit = await AnalyzeAsync("""
                namespace NUnit.Framework { public class TestAttribute : System.Attribute { } }
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [NUnit.Framework.Test] public void Home() { }
                }
                """);
            nunit.Should().Contain(diagnostic => diagnostic.Id == "BREAK5102");

            var tunit = await AnalyzeAsync("""
                namespace TUnit.Core { public class TestAttribute : System.Attribute { } }
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TUnit.Core.Test] public void Home() { }
                }
                """);
            tunit.Should().Contain(diagnostic => diagnostic.Id == "BREAK5102");

            var theory = await AnalyzeAsync("""
                namespace Xunit { public class TheoryAttribute : System.Attribute { } }
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [Xunit.Theory] public void Home() { }
                }
                """);
            theory.Should().Contain(diagnostic => diagnostic.Id == "BREAK5102");
        }

        [TestMethod]
        public async Task Analyze_SyncTestSetup_ReportsBreak5101()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public void Setup() => TestSetup();
                    [TestMethod] public void Home() { }
                }
                """);

            diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "BREAK5101")
                .Which.GetMessage().Should().Contain("TestSetup").And.Contain("TestSetupAsync");
            diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "BREAK5102");
        }

        [TestMethod]
        public async Task Analyze_SyncTestTearDown_ReportsBreak5101()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestCleanup] public void Cleanup() { this.TestTearDown(); }
                    [TestMethod] public void Home() { }
                }
                """);

            diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "BREAK5101")
                .Which.GetMessage().Should().Contain("TestTearDown").And.Contain("TestTearDownAsync");
        }

        [TestMethod]
        public async Task Analyze_MissingTestSetupAsync_ReportsBreak5102()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestMethod] public void Home() { }
                }
                """);

            diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "BREAK5102");
        }

        [TestMethod]
        public async Task Analyze_TestSetupAsyncInTestMethod_DoesNotReportBreak5102()
        {
            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestMethod] public async System.Threading.Tasks.Task Home() => await TestSetupAsync();
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5102");
        }

        [TestMethod]
        public async Task Analyze_WebAssemblyWithoutClient_ReportsBreak5103()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public WasmTests() { Mode = CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly; }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """);

            diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "BREAK5103")
                .Which.GetMessage().Should().Contain("WebAssembly").And.Contain("UseClientAssembly");
        }

        [TestMethod]
        public async Task Analyze_AutoWithoutClient_ReportsBreak5103()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class AutoTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public AutoTests() { Mode = CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.Auto; }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """);

            diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "BREAK5103")
                .Which.GetMessage().Should().Contain("Auto");
        }

        [TestMethod]
        public async Task Analyze_ModeAssignedWithIntegerConstants_ReportsBreak5103()
        {
            var wasm = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public WasmTests() { Mode = (CloudNimble.Breakdance.Blazor.Headless.InteractiveMode)1; }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """);
            wasm.Should().Contain(diagnostic => diagnostic.Id == "BREAK5103");

            var auto = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class AutoTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public AutoTests() { Mode = (CloudNimble.Breakdance.Blazor.Headless.InteractiveMode)2; }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """);
            auto.Should().Contain(diagnostic => diagnostic.Id == "BREAK5103");
        }

        [TestMethod]
        public async Task Analyze_UseClientAssemblyWebAssembly_DoesNotReportBreak5103()
        {
            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public WasmTests() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5103");
        }

        [TestMethod]
        public async Task Analyze_UseClientAssemblyWithoutModeArgument_DoesNotReportBreak5103()
        {
            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public WasmTests() { UseClientAssembly<Client>(); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5103");
        }

        [TestMethod]
        public async Task Analyze_UseClientAssemblyInTestMethod_ReportsBreak5104()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly); }
                }
                """);

            diagnostics.Should().Contain(diagnostic => diagnostic.Id == "BREAK5104" && diagnostic.GetMessage().Contains("UseClientAssembly"));
        }

        [TestMethod]
        public async Task Analyze_UseRootComponentAndModeInTestMethod_ReportsBreak5104()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod]
                    public void Home()
                    {
                        UseRootComponent<App>();
                        Mode = CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.Server;
                    }
                }
                """);

            diagnostics.Count(diagnostic => diagnostic.Id == "BREAK5104").Should().Be(2);
        }

        [TestMethod]
        public async Task Analyze_CircuitOnWebAssembly_ReportsBreak5105()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public WasmTests() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { Circuit.ShouldHaveOpened(); }
                }
                """);

            diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "BREAK5105");
        }

        [TestMethod]
        public async Task Analyze_CircuitOnServerAndAuto_DoesNotReportBreak5105()
        {
            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class ServerTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { Circuit.ShouldHaveOpened(); }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5105");

            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class AutoTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public AutoTests() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.Auto); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { Circuit.ShouldHaveOpened(); }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5105");
        }

        [TestMethod]
        public async Task Analyze_WithoutInteractiveModeType_DoesNotArmAMode()
        {
            const string stubs = """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                namespace CloudNimble.Breakdance.AspNetCore.Headless
                {
                    public class AspNetCoreHeadlessBreakdanceTestBase : CloudNimble.Breakdance.Assemblies.BreakdanceTestBase { }
                }
                namespace CloudNimble.Breakdance.Blazor.Headless
                {
                    public class BlazorHeadlessBreakdanceTestBase : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                    {
                        public int Mode { get; set; }
                        public void UseClientAssembly<TClient>(int mode) { }
                    }
                    public class BlazorHeadlessBreakdanceTestBase<TRoot> : BlazorHeadlessBreakdanceTestBase { }
                }
                public class App { }
                public class Client { }
                """;

            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public HomeTests() { Mode = 1; UseClientAssembly<Client>(1); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """, stubs: stubs)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5103");
        }

        [TestMethod]
        public async Task Analyze_NonModeAssignment_IsIgnored()
        {
            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public HomeTests() { Name = "home"; }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5104");
        }

        [TestMethod]
        public async Task Analyze_AspNetCoreHeadless_DoesNotReportBlazorRules()
        {
            var diagnostics = await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """);

            diagnostics.Where(diagnostic => diagnostic.Id is "BREAK5103" or "BREAK5104" or "BREAK5105").Should().BeEmpty();
        }

        [TestMethod]
        public async Task Analyze_ModeVariable_DoesNotArmWebAssembly()
        {
            (await AnalyzeAsync("""
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public WasmTests()
                    {
                        var mode = CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly;
                        UseClientAssembly<Client>(mode);
                    }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { Circuit.ShouldHaveOpened(); }
                }
                """)).Should().NotContain(diagnostic => diagnostic.Id == "BREAK5105");
        }

        [TestMethod]
        public async Task CodeFix_5100_AddsDoNotParallelize()
        {
            var source = """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { }
                }
                """;

            var (fixedSource, _) = await FixAsync(source, "BREAK5100", new HeadlessDoNotParallelizeCodeFixProvider());
            fixedSource.Should().Contain("[DoNotParallelize]");
        }

        [TestMethod]
        public async Task CodeFix_5100_AddsMsTestUsing()
        {
            var (fixedSource, _) = await FixAsync("""
                using System;
                [Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [Microsoft.VisualStudio.TestTools.UnitTesting.TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod] public void Home() { }
                }
                """, "BREAK5100", new HeadlessDoNotParallelizeCodeFixProvider(), prependUsings: false);
            fixedSource.Should().Contain("using Microsoft.VisualStudio.TestTools.UnitTesting");
        }

        [TestMethod]
        public async Task CodeFix_5101_WhenTheCallIsInsideALambda_ReplacesTheInvocation()
        {
            var (fixedSource, _) = await FixAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public void Setup() { System.Action a = () => TestSetup(); }
                    [TestMethod] public void Home() { }
                }
                """, "BREAK5101", new HeadlessReplaceSyncSetupCodeFixProvider());

            fixedSource.Should().Contain("TestSetupAsync()");
        }

        [TestMethod]
        public async Task CodeFix_5101_ReplacesExpressionBody()
        {
            var (fixedSource, _) = await FixAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public void Setup() => TestSetup();
                    [TestMethod] public void Home() { }
                }
                """, "BREAK5101", new HeadlessReplaceSyncSetupCodeFixProvider());

            fixedSource.Should().Contain("TestSetupAsync()").And.Contain("Task Setup()");
        }

        [TestMethod]
        public async Task CodeFix_5101_ReplacesBlockCallAndThisTearDown()
        {
            var (fixedSource, _) = await FixAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestCleanup] public void Cleanup() { this.TestTearDown(); }
                    [TestMethod] public void Home() { }
                }
                """, "BREAK5101", new HeadlessReplaceSyncSetupCodeFixProvider());

            fixedSource.Should().Contain("TestTearDownAsync()").And.Contain("Task Cleanup()");
        }

        [TestMethod]
        public async Task CodeFix_5102_AddsLifecycleMethods()
        {
            var (fixedSource, _) = await FixAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestMethod] public void Home() { }
                }
                """, "BREAK5102", new HeadlessAddAsyncSetupCodeFixProvider());

            fixedSource.Should().Contain("TestInitialize").And.Contain("TestSetupAsync()").And.Contain("TestCleanup").And.Contain("TestTearDownAsync()");
        }

        [TestMethod]
        public async Task CodeFix_5105_RemovesCircuitStatement()
        {
            var (fixedSource, _) = await FixAsync("""
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public WasmTests() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void Home() { Circuit.ShouldHaveOpened(); }
                }
                """, "BREAK5105", new HeadlessRemoveCircuitAssertionsCodeFixProvider());

            fixedSource.Should().NotContain("Circuit.ShouldHaveOpened");
        }

        [TestMethod]
        public async Task CodeFix_5101_InAConstructor_ReplacesTheCall()
        {
            var (fixedSource, _) = await FixAsync("""
                [TestClass]
                [DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    public HomeTests() { TestSetup(); }
                    [TestMethod] public void Home() { }
                }
                """, "BREAK5101", new HeadlessReplaceSyncSetupCodeFixProvider());

            fixedSource.Should().Contain("TestSetupAsync()");
        }

        [TestMethod]
        public async Task CodeFix_5102_OnAClassWithoutUsings_AddsLifecycleMethods()
        {
            var (fixedSource, _) = await FixAsync("""
                [Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
                [Microsoft.VisualStudio.TestTools.UnitTesting.DoNotParallelize]
                public class HomeTests : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod] public void Home() { }
                }
                """, "BREAK5102", new HeadlessAddAsyncSetupCodeFixProvider(), prependUsings: false);

            fixedSource.Should().Contain("TestInitialize").And.Contain("using Microsoft.VisualStudio.TestTools.UnitTesting");
        }

        [TestMethod]
        public async Task CodeFix_5105_WhenTheCallIsNotAStatement_OffersNothing()
        {
            var project = CreateProject(("Stubs.cs", HeadlessStubs), ("Tests.cs", TestUsings + """
                [TestClass]
                [DoNotParallelize]
                public class WasmTests : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public WasmTests() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public CloudNimble.Breakdance.Blazor.Headless.CircuitAssertions Home() => Circuit.ShouldHaveOpened();
                }
                """));
            var compilation = await project.GetCompilationAsync();
            var diagnostic = (await compilation!.WithAnalyzers([new BreakdanceBlazorUsageAnalyzer()]).GetAnalyzerDiagnosticsAsync())
                .First(candidate => candidate.Id == "BREAK5105");
            var document = project.GetDocument(diagnostic.Location.SourceTree!)!;
            var actions = new List<CodeAction>();
            await new HeadlessRemoveCircuitAssertionsCodeFixProvider().RegisterCodeFixesAsync(
                new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None));
            actions.Should().BeEmpty();
        }

        [TestMethod]
        public async Task CodeFix_WhenTheNodeIsNotTheExpectedSyntax_OffersNothing()
        {
            var document = CreateDocument("class A { }");
            var tree = await document.GetSyntaxTreeAsync();
            var diagnostic = Diagnostic.Create(BreakdanceDiagnostics.HeadlessMissingDoNotParallelize, Location.Create(tree!, new TextSpan(0, 5)), "A");
            var actions = new List<CodeAction>();
            await new HeadlessDoNotParallelizeCodeFixProvider().RegisterCodeFixesAsync(
                new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None));
            // The span covers 'class', which still has a TypeDeclaration ancestor, so a fix is offered.
            actions.Should().ContainSingle();

            var invocationDiagnostic = Diagnostic.Create(BreakdanceDiagnostics.HeadlessSyncSetup, Location.Create(tree!, new TextSpan(0, 5)), "A", "TestSetup", "TestSetupAsync");
            var syncActions = new List<CodeAction>();
            await new HeadlessReplaceSyncSetupCodeFixProvider().RegisterCodeFixesAsync(
                new CodeFixContext(document, invocationDiagnostic, (action, _) => syncActions.Add(action), CancellationToken.None));
            syncActions.Should().BeEmpty();

            var circuitDiagnostic = Diagnostic.Create(BreakdanceDiagnostics.HeadlessCircuitOnWebAssembly, Location.Create(tree!, new TextSpan(0, 5)), "A");
            var circuitActions = new List<CodeAction>();
            await new HeadlessRemoveCircuitAssertionsCodeFixProvider().RegisterCodeFixesAsync(
                new CodeFixContext(document, circuitDiagnostic, (action, _) => circuitActions.Add(action), CancellationToken.None));
            circuitActions.Should().BeEmpty();

            var usingDocument = CreateDocument("using System; class A { }");
            var usingTree = await usingDocument.GetSyntaxTreeAsync();
            var usingSpan = Location.Create(usingTree!, new TextSpan(0, 5));
            var setupActions = new List<CodeAction>();
            await new HeadlessAddAsyncSetupCodeFixProvider().RegisterCodeFixesAsync(
                new CodeFixContext(usingDocument, Diagnostic.Create(BreakdanceDiagnostics.HeadlessMissingAsyncSetup, usingSpan, "A"), (action, _) => setupActions.Add(action), CancellationToken.None));
            setupActions.Should().BeEmpty();
            var parallelizeActions = new List<CodeAction>();
            await new HeadlessDoNotParallelizeCodeFixProvider().RegisterCodeFixesAsync(
                new CodeFixContext(usingDocument, Diagnostic.Create(BreakdanceDiagnostics.HeadlessMissingDoNotParallelize, usingSpan, "A"), (action, _) => parallelizeActions.Add(action), CancellationToken.None));
            parallelizeActions.Should().BeEmpty();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Runs the usage analyzer on <paramref name="source"/> plus Headless stubs.
        /// </summary>
        private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source, bool includeStubs = true, string stubs = null)
        {
            var project = includeStubs
                ? CreateProject(("Stubs.cs", stubs ?? HeadlessStubs), ("Tests.cs", TestUsings + source))
                : CreateProject(("Tests.cs", source));
            var compilation = await project.GetCompilationAsync();
            return await compilation!.WithAnalyzers([new BreakdanceBlazorUsageAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        }

        /// <summary>
        /// Creates a project that references the shared runtime, MSTest and Breakdance.Assemblies.
        /// </summary>
        private static Project CreateProject(params (string Name, string Source)[] files)
        {
            var project = new AdhocWorkspace().AddProject(ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Create(),
                "Consumer",
                "Consumer",
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                metadataReferences: References.Value));

            var solution = project.Solution;
            foreach (var (name, source) in files)
            {
                solution = solution.AddDocument(DocumentId.CreateNewId(project.Id), name, SourceText.From(source));
            }

            return solution.GetProject(project.Id)!;
        }

        /// <summary>
        /// Creates a one-file project for code-fix registration tests.
        /// </summary>
        private static Document CreateDocument(string source) => CreateProject(("A.cs", source)).Documents.Single();

        /// <summary>
        /// Applies one code fix for <paramref name="diagnosticId"/>.
        /// </summary>
        private static async Task<(string Source, IReadOnlyList<Diagnostic> Diagnostics)> FixAsync(
            string source,
            string diagnosticId,
            CodeFixProvider provider,
            bool prependUsings = true)
        {
            var tests = prependUsings ? TestUsings + source : source;
            var project = CreateProject(("Stubs.cs", HeadlessStubs), ("Tests.cs", tests));
            var compilation = await project.GetCompilationAsync();
            var diagnostic = (await compilation!.WithAnalyzers([new BreakdanceBlazorUsageAnalyzer()]).GetAnalyzerDiagnosticsAsync())
                .First(candidate => candidate.Id == diagnosticId);
            var document = project.GetDocument(diagnostic.Location.SourceTree!)!;
            var actions = new List<CodeAction>();
            await provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None));
            actions.Should().ContainSingle();
            var operations = await actions[0].GetOperationsAsync(CancellationToken.None);
            document = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;
            return ((await document.GetTextAsync()).ToString(), (await document.Project.GetCompilationAsync())!.GetDiagnostics());
        }

        #endregion

    }

}
