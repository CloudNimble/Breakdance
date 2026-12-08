using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Extensions.MSTest2;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="BreakdanceRoslynTestBase.VerifyAnalyzerRunsWithoutWorkspacesAsync"/> and
    /// <see cref="BreakdanceRoslynTestBase.VerifyGeneratorRunsWithoutWorkspaces"/> on Breakdance's own analyzers and generators,
    /// which reference Microsoft.CodeAnalysis.Workspaces for their code fixes, and on two that touch it when they run.
    /// </summary>
    [TestClass]
    public class CommandLineCompilerTests : BreakdanceRoslynTestBase
    {

        #region Fields

        /// <summary>
        /// The MSBuild properties of a Microsoft.Testing.Platform test project, which make the baseline generator emit its code.
        /// </summary>
        private static readonly Dictionary<string, string> TestingPlatformProject = new()
        {
            ["IsTestingPlatformApplication"] = "true",
            ["MSBuildProjectDirectory"] = "C:\\Consumer",
            ["TargetFramework"] = "net10.0",
        };

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds MSTest, Breakdance.Assemblies and Breakdance.Extensions.MSTest2, which the code under test looks for.
        /// </summary>
        /// <returns>The shared framework and those assemblies.</returns>
        public override IEnumerable<MetadataReference> GetReferences()
        {
            Type[] libraries = [typeof(TestClassAttribute), typeof(TestContext), typeof(BreakdanceTestBase), typeof(BreakdanceMSTestBase)];
            return base.GetReferences().Concat(libraries.Select(type => type.Assembly.Location).Distinct().Select(path => MetadataReference.CreateFromFile(path)));
        }

        [TestMethod]
        public async Task VerifyAnalyzerRunsWithoutWorkspaces_PassesForBreakdancesAnalyzers_OnTheCodeThatMakesThemReport()
        {
            // Every rule of the baseline analyzer, and the analyzer whose code fix uses Workspaces, report here.
            await VerifyAnalyzerRunsWithoutWorkspacesAsync<BreakdanceBaselineAnalyzer>(
                "public class G { [CloudNimble.Breakdance.Assemblies.BreakdanceBaseline] private static int M(int count) => 0; }",
                cancellationToken: CurrentTestContext.CancellationToken);
            await VerifyAnalyzerRunsWithoutWorkspacesAsync<BreakdanceMSTestBaseAnalyzer>(
                "public class OrdersTests : CloudNimble.Breakdance.Extensions.MSTest2.BreakdanceMSTestBase { }",
                cancellationToken: CurrentTestContext.CancellationToken);
            await VerifyAnalyzerRunsWithoutWorkspacesAsync<BreakdanceBlazorUsageAnalyzer>(
                "public class HomeTests { }",
                cancellationToken: CurrentTestContext.CancellationToken);
        }

        [TestMethod]
        public void VerifyGeneratorRunsWithoutWorkspaces_PassesForBreakdancesGenerators()
        {
            const string source = """
                [assembly: CloudNimble.Breakdance.Assemblies.BreakdancePublicApi<CloudNimble.Breakdance.Assemblies.BreakdanceTestBase>]
                public class G { [CloudNimble.Breakdance.Assemblies.BreakdanceBaseline] public static void M(string projectPath) { } }
                """;

            VerifyGeneratorRunsWithoutWorkspaces<BreakdanceBaselineGenerator>(source, TestingPlatformProject);
            VerifyGeneratorRunsWithoutWorkspaces<BreakdancePublicApiGenerator>(source, TestingPlatformProject);
            VerifyGeneratorRunsWithoutWorkspaces<BreakdanceTestContextGenerator>(source);
        }

        [TestMethod]
        public async Task VerifyAnalyzerRunsWithoutWorkspaces_FailsForAnAnalyzerThatTouchesWorkspaces()
        {
            await FluentActions.Awaiting(() => VerifyAnalyzerRunsWithoutWorkspacesAsync<WorkspacesAnalyzer>("class A { }", cancellationToken: CurrentTestContext.CancellationToken))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("The analyzer 'WorkspacesAnalyzer' needs Microsoft.CodeAnalysis.Workspaces, which the command-line compiler does not load, so it fails in dotnet build (RS1038).*");
        }

        [TestMethod]
        public async Task WorkspacesAnalyzer_RunsWhereWorkspacesIsLoaded_AsInTheIde()
        {
            // The control for the test above: the same analyzer passes in the test's own load context.
            await CreateAnalyzerTest<WorkspacesAnalyzer>("class A { }").RunAsync(CurrentTestContext.CancellationToken);
        }

        [TestMethod]
        public void VerifyGeneratorRunsWithoutWorkspaces_FailsForAGeneratorThatTouchesWorkspaces()
        {
            FluentActions.Invoking(() => VerifyGeneratorRunsWithoutWorkspaces<WorkspacesGenerator>("class A { }"))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("The generator 'WorkspacesGenerator' needs Microsoft.CodeAnalysis.Workspaces, which the command-line compiler does not load*");

            RunGenerator(new WorkspacesGenerator(), "class A { }").Results.Single().GeneratedSources.Should().ContainSingle("it works where Workspaces is loaded");
        }

        #endregion

    }

}
