using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies that <see cref="BreakdanceRoslynTestBase.CreateCodeFixTest{TAnalyzer, TCodeFix}"/> runs a code fix on the compiler
    /// host and on the IDE host.
    /// </summary>
    [TestClass]
    public class CodeFixHostTests : BreakdanceRoslynTestBase
    {

        #region Fields

        private const string BatchSource = """
            public static class Api
            {
                [System.Obsolete("Use New.", DiagnosticId = "BDHOST0001")]
                public static void Old() { }

                public static void New() { }
            }

            public class Sample
            {
                public void M()
                {
                    {|#0:Api.Old()|};
                    {|#1:Api.Old()|};
                }
            }
            """;

        private const string BatchFixed = """
            public static class Api
            {
                [System.Obsolete("Use New.", DiagnosticId = "BDHOST0001")]
                public static void Old() { }

                public static void New() { }
            }

            public class Sample
            {
                public void M()
                {
                    Api.New();
                    Api.New();
                }
            }
            """;

        private const string SolutionlessSource = """
            public static class Api
            {
                [System.Obsolete("Use New.", DiagnosticId = "BDHOST0002")]
                public static void Old() { }

                public static void New() { }
            }

            public class Sample
            {
                public void M() => {|#0:Api.Old()|};
            }
            """;

        private const string SolutionlessFixed = """
            public static class Api
            {
                [System.Obsolete("Use New.", DiagnosticId = "BDHOST0002")]
                public static void Old() { }

                public static void New() { }
            }

            public class Sample
            {
                public void M() => Api.New();
            }
            """;

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds Breakdance.Assemblies, which <c>[BreakdanceManifestGenerator]</c> lives in.
        /// </summary>
        /// <returns>The shared framework and that assembly.</returns>
        public override IEnumerable<MetadataReference> GetReferences()
        {
            return base.GetReferences().Append(MetadataReference.CreateFromFile(typeof(BreakdanceTestBase).Assembly.Location));
        }

        /// <summary>
        /// A compiler id fixed by <see cref="WellKnownFixAllProviders.BatchFixer"/> fails when Fix All sees only analyzer diagnostics.
        /// </summary>
        /// <returns>A task that completes when the assertion has been checked.</returns>
        [TestMethod]
        public async Task CreateCodeFixTest_BothHosts_RejectsBatchFixerForACompilerId()
        {
            var thrown = await FluentActions.Awaiting(() => BatchTest().RunAsync(CurrentTestContext.CancellationToken)).Should().ThrowAsync<Exception>();
            thrown.Which.ToString().Should().Contain("IDE");
        }

        /// <summary>
        /// <c>BREAK7000</c> is found by its own Fix All provider, so both hosts produce the same source.
        /// </summary>
        /// <returns>A task that completes when the code fix has been checked.</returns>
        [TestMethod]
        public async Task CreateCodeFixTest_BothHosts_RewritesBreak7000()
        {
            await Break7000Test().RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// The compiler host supplies the compiler id, so <see cref="WellKnownFixAllProviders.BatchFixer"/> renames both calls.
        /// </summary>
        /// <returns>A task that completes when the code fix has been checked.</returns>
        [TestMethod]
        public async Task CreateCodeFixTest_CompilerHost_FixesACompilerIdWithBatchFixer()
        {
            var test = BatchTest();
            test.Hosts = CodeFixHost.Compiler;
            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        /// <summary>
        /// A custom action that does not override <c>GetChangedSolutionAsync</c> fails the way Visual Studio fails.
        /// </summary>
        /// <returns>A task that completes when the assertion has been checked.</returns>
        [TestMethod]
        public async Task CreateCodeFixTest_RejectsAnActionThatDoesNotReturnItsSolution()
        {
            var thrown = await FluentActions.Awaiting(() => SolutionlessTest().RunAsync(CurrentTestContext.CancellationToken)).Should().ThrowAsync<NotSupportedException>();
            thrown.Which.Message.Should().Contain(nameof(SolutionlessCodeAction));
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// A test that renames two <c>Old</c> calls through <see cref="CompilerIdBatchCodeFix"/>.
        /// </summary>
        /// <returns>The configured test.</returns>
        private BreakdanceCodeFixTest<CompilerIdBatchAnalyzer, CompilerIdBatchCodeFix> BatchTest()
        {
            DiagnosticResult[] expected =
            [
                new DiagnosticResult("BDHOST0001", DiagnosticSeverity.Warning).WithLocation(0),
                new DiagnosticResult("BDHOST0001", DiagnosticSeverity.Warning).WithLocation(1),
            ];
            return CreateCodeFixTest<CompilerIdBatchAnalyzer, CompilerIdBatchCodeFix>(BatchSource, BatchFixed, expected);
        }

        /// <summary>
        /// A test that replaces two <c>[BreakdanceManifestGenerator]</c> attributes.
        /// </summary>
        /// <returns>The configured test.</returns>
        private BreakdanceCodeFixTest<CompilerDiagnosticCodeFixAnalyzer, BreakdanceManifestGeneratorCodeFixProvider> Break7000Test()
        {
            const string source = """
                using CloudNimble.Breakdance.Assemblies;

                public static class Alpha
                {
                    [{|#0:BreakdanceManifestGenerator|}] public static void Write() { }
                    [{|#1:BreakdanceManifestGenerator|}] public static void WriteToo() { }
                }
                """;
            const string fixedSource = """
                using CloudNimble.Breakdance.Assemblies;

                public static class Alpha
                {
                    [BreakdanceBaseline] public static void Write() { }
                    [BreakdanceBaseline] public static void WriteToo() { }
                }
                """;
            DiagnosticResult[] expected =
            [
                new DiagnosticResult("BREAK7000", DiagnosticSeverity.Warning).WithLocation(0),
                new DiagnosticResult("BREAK7000", DiagnosticSeverity.Warning).WithLocation(1),
            ];
            return CreateCodeFixTest<BreakdanceManifestGeneratorCodeFixProvider>(source, fixedSource, expected);
        }

        /// <summary>
        /// A test that renames one <c>Old</c> call through <see cref="SolutionlessCodeAction"/>.
        /// </summary>
        /// <returns>The configured test.</returns>
        private BreakdanceCodeFixTest<CompilerIdBatchAnalyzer, SolutionlessCodeFix> SolutionlessTest()
        {
            var expected = new DiagnosticResult("BDHOST0002", DiagnosticSeverity.Warning).WithLocation(0);
            return CreateCodeFixTest<CompilerIdBatchAnalyzer, SolutionlessCodeFix>(SolutionlessSource, SolutionlessFixed, expected);
        }

        #endregion

    }

}
