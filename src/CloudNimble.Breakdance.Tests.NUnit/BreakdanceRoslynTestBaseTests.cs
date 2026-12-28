using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using NUnit.Framework;

namespace CloudNimble.Breakdance.Tests.NUnit
{

    /// <summary>
    /// Verifies <see cref="BreakdanceRoslynTestBase"/> in an NUnit project.
    /// </summary>
    /// <remarks>
    /// The fixture keeps NUnit's default of one instance for all its tests, which the assembly runs in parallel, so these tests
    /// also show that the base class keeps no state between tests.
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
        /// Adds NUnit, so Breakdance's test context generator finds the framework it generates for.
        /// </summary>
        /// <returns>The shared framework and NUnit.</returns>
        public override IEnumerable<MetadataReference> GetReferences()
        {
            return base.GetReferences().Append(MetadataReference.CreateFromFile(typeof(TestContext).Assembly.Location));
        }

        /// <summary>
        /// Writes this project's generator baseline, when run by <c>dotnet breakdance generate</c>.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        [BreakdanceBaseline]
        public void WriteCurrentTestContextBaseline(string projectPath)
        {
            GeneratorBaselineHelpers.WriteBaseline(projectPath, BaselineName, RunGenerator(new BreakdanceTestContextGenerator(), "class A { }"));
        }

        [Test]
        public async Task CreateAnalyzerTest_WithAnOlderLanguageVersion_ReportsBreak0400()
        {
            var test = CreateAnalyzerTest<BreakdanceLanguageVersionAnalyzer>(
                "{|#0:namespace|} App { class C { } }",
                new DiagnosticResult("BREAK0400", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("12.0", 14));
            test.SetLanguageVersion(LanguageVersion.CSharp12);

            await test.RunAsync(TestContext.CurrentContext.CancellationToken);
        }

        [Test]
        public async Task CreateAnalyzerTest_WhenTheDiagnosticIsMissing_Throws()
        {
            var test = CreateAnalyzerTest<BreakdanceLanguageVersionAnalyzer>("namespace App { class C { } }", new DiagnosticResult("BREAK0400", DiagnosticSeverity.Warning));

            await FluentActions.Awaiting(() => test.RunAsync(TestContext.CurrentContext.CancellationToken)).Should().ThrowAsync<Exception>();
        }

        [Test]
        public void CurrentTestContext_InARoslynTestClass_IsThisTest()
        {
            CurrentTestContext.Test.MethodName.Should().Be(nameof(CurrentTestContext_InARoslynTestClass_IsThisTest));
        }

        [Test]
        public void RunGenerator_GeneratesCurrentTestContextForNUnit()
        {
            var source = RunGenerator(new BreakdanceTestContextGenerator(), "class A { }").Results.Single().GeneratedSources
                .Single(generated => generated.HintName == "BreakdanceTestContext.g.cs").SourceText.ToString();

            source.Should().Contain("global::NUnit.Framework.TestContext.CurrentContext");
        }

        [Test]
        public async Task RunGenerator_OnOneInstanceFromManyThreads_GivesEveryCallTheSameOutput()
        {
            var outputs = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
                string.Join("\n", RunGenerator(new BreakdanceTestContextGenerator(), "class A { }").Results.Single().GeneratedSources.Select(generated => generated.SourceText.ToString())))));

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

    }

}
