using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace CloudNimble.Breakdance.Tests.TUnit
{

    /// <summary>
    /// Verifies <see cref="BreakdanceRoslynTestBase"/> in a TUnit project.
    /// </summary>
    /// <remarks>
    /// TUnit gives a test its cancellation token as a parameter, so the asynchronous tests take one.
    /// </remarks>
    public partial class BreakdanceRoslynTestBaseTests : BreakdanceRoslynTestBase
    {

        #region Fields

        /// <summary>
        /// The name the generator baseline is kept under.
        /// </summary>
        private const string BaselineName = "CurrentTestContext";

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds TUnit, so Breakdance's test context generator finds the framework it generates for.
        /// </summary>
        /// <returns>The shared framework and TUnit's core assembly.</returns>
        public override IEnumerable<MetadataReference> GetReferences()
        {
            return base.GetReferences().Append(MetadataReference.CreateFromFile(typeof(TestContext).Assembly.Location));
        }

        [Test]
        public async Task CreateAnalyzerTest_WithAnOlderLanguageVersion_ReportsBreak0400(CancellationToken cancellationToken)
        {
            var test = CreateAnalyzerTest<BreakdanceLanguageVersionAnalyzer>(
                "{|#0:namespace|} App { class C { } }",
                new DiagnosticResult("BREAK0400", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("12.0", 14));
            test.SetLanguageVersion(LanguageVersion.CSharp12);

            await test.RunAsync(cancellationToken);
        }

        [Test]
        public async Task CreateAnalyzerTest_WhenTheDiagnosticIsMissing_Throws(CancellationToken cancellationToken)
        {
            var test = CreateAnalyzerTest<BreakdanceLanguageVersionAnalyzer>("namespace App { class C { } }", new DiagnosticResult("BREAK0400", DiagnosticSeverity.Warning));

            await FluentActions.Awaiting(() => test.RunAsync(cancellationToken)).Should().ThrowAsync<Exception>();
        }

        [Test]
        public void CurrentTestContext_InARoslynTestClass_IsThisTest()
        {
            CurrentTestContext.Metadata.TestDetails.MethodName.Should().Be(nameof(CurrentTestContext_InARoslynTestClass_IsThisTest));
        }

        [Test]
        public void RunGenerator_GeneratesCurrentTestContextForTUnit()
        {
            var source = RunGenerator(new BreakdanceTestContextGenerator(), "class A { }").Results.Single().GeneratedSources
                .Single(generated => generated.HintName == "BreakdanceTestContext.g.cs").SourceText.ToString();

            source.Should().Contain("global::TUnit.Core.TestContext.Current");
        }

        [Test]
        public async Task RunGenerator_OnOneInstanceFromManyThreads_GivesEveryCallTheSameOutput(CancellationToken cancellationToken)
        {
            var outputs = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
                string.Join("\n", RunGenerator(new BreakdanceTestContextGenerator(), "class A { }").Results.Single().GeneratedSources.Select(generated => generated.SourceText.ToString())),
                cancellationToken)));

            outputs.Distinct().Should().ContainSingle();
        }

        [Test]
        public void VerifyGeneratorCaching_PassesForBreakdancesTestContextGenerator()
        {
            VerifyGeneratorCaching(new BreakdanceTestContextGenerator(), "class A { void M() { } }", "class A { void M() { int x = 1; } }");
        }

        [Test]
        public void VerifyGeneratorCaching_ForAStepThatDoesNotExist_Throws()
        {
            FluentActions.Invoking(() => VerifyGeneratorCaching(new BreakdanceTestContextGenerator(), "class A { }", "class A { }", ["Missing"]))
                .Should().Throw<InvalidOperationException>().WithMessage("*No step is named 'Missing'*");
        }

        [Test]
        public void VerifyBaseline_MatchesTheBaselineThisProjectKeeps()
        {
            GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new BreakdanceTestContextGenerator(), "class A { }"));
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Writes this project's generator baseline, when run by <c>dotnet breakdance generate</c>.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        /// <remarks>
        /// Internal, because TUnit0014 rejects a public method on a test class that is not a test. Breakdance calls it from code
        /// generated into this assembly, so internal is enough.
        /// </remarks>
        [BreakdanceBaseline]
        internal void WriteCurrentTestContextBaseline(string projectPath)
        {
            GeneratorBaselineHelpers.WriteBaseline(projectPath, BaselineName, RunGenerator(new BreakdanceTestContextGenerator(), "class A { }"));
        }

        #endregion

    }

}
