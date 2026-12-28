using System;
using System.Linq;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="CodeFixFixAllSources"/>.
    /// </summary>
    [TestClass]
    public class CodeFixFixAllSourcesTests : BreakdanceRoslynTestBase
    {

        #region Public Methods

        /// <summary>
        /// The Headless stubs declare the types the analyzer looks for.
        /// </summary>
        [TestMethod]
        public void HeadlessStubs_DeclareTheHeadlessBaseTypes()
        {
            CodeFixFixAllSources.HeadlessStubs.Should().Contain("AspNetCoreHeadlessBreakdanceTestBase")
                .And.Contain("BlazorHeadlessBreakdanceTestBase")
                .And.Contain("ShouldHaveOpened");
        }

        /// <summary>
        /// The quiet file declares a class and no diagnostic markup.
        /// </summary>
        [TestMethod]
        public void Quiet_HasNoMarkup()
        {
            CodeFixFixAllSources.Quiet.Should().Be("public class Quiet { }");
        }

        /// <summary>
        /// A Headless source names the class and marks it.
        /// </summary>
        [TestMethod]
        public void Headless_MarksTheClassName()
        {
            var source = CodeFixFixAllSources.Headless(2, "Gamma", parallel: false);

            source.Should().Contain("{|#2:Gamma|}").And.NotContain("[DoNotParallelize]");
            CodeFixFixAllSources.HeadlessFixed("Gamma", parallel: true).Should().Contain("[DoNotParallelize]").And.Contain("public class Gamma");
        }

        /// <summary>
        /// A missing class name is rejected.
        /// </summary>
        [TestMethod]
        public void Headless_WhenTheNameIsMissing_Throws()
        {
            FluentActions.Invoking(() => CodeFixFixAllSources.Headless(0, " ", parallel: false)).Should().Throw<ArgumentException>();
            FluentActions.Invoking(() => CodeFixFixAllSources.HeadlessFixed(null, parallel: true)).Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// A sync Headless source marks the setup call.
        /// </summary>
        [TestMethod]
        public void SyncHeadless_MarksTheSetupCall()
        {
            CodeFixFixAllSources.SyncHeadless(1, "Alpha").Should().Contain("{|#1:TestSetup()|}");
            CodeFixFixAllSources.SyncHeadlessFixed("Alpha").Should().Contain("TestSetupAsync()").And.NotContain("TestSetup()");
        }

        /// <summary>
        /// A missing class name is rejected for the sync source.
        /// </summary>
        [TestMethod]
        public void SyncHeadless_WhenTheNameIsMissing_Throws()
        {
            FluentActions.Invoking(() => CodeFixFixAllSources.SyncHeadless(0, "")).Should().Throw<ArgumentException>();
            FluentActions.Invoking(() => CodeFixFixAllSources.SyncHeadlessFixed("")).Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// A missing-setup source marks the class and the fixed source adds setup and teardown.
        /// </summary>
        [TestMethod]
        public void MissingSetup_MarksTheClass_AndTheFixAddsSetup()
        {
            CodeFixFixAllSources.MissingSetup(0, "Alpha").Should().Contain("{|#0:Alpha|}").And.NotContain("TestSetupAsync");
            CodeFixFixAllSources.MissingSetupFixed("Alpha").Should().Contain("TestSetupAsync").And.Contain("TestTearDownAsync");
        }

        /// <summary>
        /// A missing class name is rejected for the missing-setup source.
        /// </summary>
        [TestMethod]
        public void MissingSetup_WhenTheNameIsMissing_Throws()
        {
            FluentActions.Invoking(() => CodeFixFixAllSources.MissingSetup(0, null)).Should().Throw<ArgumentException>();
            FluentActions.Invoking(() => CodeFixFixAllSources.MissingSetupFixed("")).Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// A Circuit source marks the assertion, and the fixed source removes it.
        /// </summary>
        [TestMethod]
        public void Circuit_MarksTheAssertion_AndTheFixRemovesIt()
        {
            CodeFixFixAllSources.Circuit(0, "Alpha").Should().Contain("{|#0:Circuit.ShouldHaveOpened()|}");
            CodeFixFixAllSources.CircuitFixed("Alpha").Should().NotContain("ShouldHaveOpened");
        }

        /// <summary>
        /// A missing class name is rejected for the Circuit source.
        /// </summary>
        [TestMethod]
        public void Circuit_WhenTheNameIsMissing_Throws()
        {
            FluentActions.Invoking(() => CodeFixFixAllSources.Circuit(0, "\t")).Should().Throw<ArgumentException>();
            FluentActions.Invoking(() => CodeFixFixAllSources.CircuitFixed(null)).Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// Adding the pair puts the quiet file and the second project on the test.
        /// </summary>
        [TestMethod]
        public void AddPair_AddsTheQuietFileAndTheOtherProject()
        {
            var test = CreateCodeFixTest<BreakdancePartialClassCodeFixProvider>("class A { }", "class A { }");

            CodeFixFixAllSources.AddPair(test, "class B { }", "class B { }", "class C { }", "class C { }");

            test.TestState.Sources.Select(file => file.content.ToString()).Should().Contain(CodeFixFixAllSources.Quiet);
            test.TestState.AdditionalProjects.Should().ContainKey("Other");
            test.TestState.AdditionalProjects["Other"].Sources.Should().ContainSingle()
                .Which.content.ToString().Should().Be("class C { }");
            test.TestState.AdditionalProjects["Other"].AdditionalReferences.Should().NotBeEmpty();
        }

        /// <summary>
        /// A missing test or source is rejected.
        /// </summary>
        [TestMethod]
        public void AddPair_WhenAnArgumentIsMissing_Throws()
        {
            var test = CreateCodeFixTest<BreakdancePartialClassCodeFixProvider>("class A { }", "class A { }");

            FluentActions.Invoking(() => CodeFixFixAllSources.AddPair<CompilerDiagnosticCodeFixAnalyzer, BreakdancePartialClassCodeFixProvider>(null, "a", "a", "a", "a")).Should().Throw<ArgumentNullException>();
            FluentActions.Invoking(() => CodeFixFixAllSources.AddPair(test, null, "a", "a", "a")).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// The Headless stubs are added to both states.
        /// </summary>
        [TestMethod]
        public void AddHeadlessSources_AddsTheStubsToBothStates()
        {
            var test = CreateCodeFixTest<BreakdanceBlazorUsageAnalyzer, HeadlessDoNotParallelizeCodeFixProvider>("class A { }", "class A { }");

            CodeFixFixAllSources.AddHeadlessSources(test);

            test.TestState.Sources.Select(file => file.content.ToString()).Should().Contain(CodeFixFixAllSources.HeadlessStubs);
            test.FixedState.Sources.Select(file => file.content.ToString()).Should().Contain(CodeFixFixAllSources.HeadlessStubs);
        }

        /// <summary>
        /// A missing test is rejected.
        /// </summary>
        [TestMethod]
        public void AddHeadlessSources_WhenTheTestIsMissing_Throws()
        {
            FluentActions.Invoking(() => CodeFixFixAllSources.AddHeadlessSources<HeadlessDoNotParallelizeCodeFixProvider>(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// A present class name is accepted.
        /// </summary>
        [TestMethod]
        public void RequireName_WhenTheNameIsPresent_DoesNotThrow()
        {
            FluentActions.Invoking(() => CodeFixFixAllSources.RequireName("Alpha")).Should().NotThrow();
        }

        /// <summary>
        /// A missing class name is rejected.
        /// </summary>
        [TestMethod]
        public void RequireName_WhenTheNameIsMissing_Throws()
        {
            FluentActions.Invoking(() => CodeFixFixAllSources.RequireName(null)).Should().Throw<ArgumentException>();
            FluentActions.Invoking(() => CodeFixFixAllSources.RequireName("")).Should().Throw<ArgumentException>();
            FluentActions.Invoking(() => CodeFixFixAllSources.RequireName(" ")).Should().Throw<ArgumentException>();
        }

        #endregion

    }

}
