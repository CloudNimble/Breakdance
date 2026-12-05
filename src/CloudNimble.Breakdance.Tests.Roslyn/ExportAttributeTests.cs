using System;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="BreakdanceRoslynTestBase.VerifyExportAttributes"/> on Breakdance's analyzer assembly, which exports
    /// everything, and on this assembly, whose analyzers and generators are deliberately not exported.
    /// </summary>
    [TestClass]
    public class ExportAttributeTests : BreakdanceRoslynTestBase
    {

        #region Public Methods

        [TestMethod]
        public void VerifyExportAttributes_PassesForBreakdancesAnalyzersCodeFixesAndGenerators()
        {
            VerifyExportAttributes(typeof(BreakdanceBaselineAnalyzer).Assembly);
        }

        [TestMethod]
        public void VerifyExportAttributes_ReportsEveryTypeThatWouldNeverRun()
        {
            var assembly = typeof(ClassNamesGenerator).Assembly;

            FluentActions.Invoking(() => VerifyExportAttributes(assembly))
                .Should().Throw<InvalidOperationException>()
                .Which.Message.Should().Contain("type(s) in 'CloudNimble.Breakdance.Tests.Roslyn' would never run in a compiler or the IDE for C#:")
                    .And.Contain("- CloudNimble.Breakdance.Tests.Roslyn.ClassNamesGenerator: it has no [Generator] attribute; add [Generator(LanguageNames.CSharp)]")
                    .And.Contain("- CloudNimble.Breakdance.Tests.Roslyn.WorkspacesAnalyzer: it has no [DiagnosticAnalyzer] attribute; add [DiagnosticAnalyzer(LanguageNames.CSharp)]")
                    .And.Contain("- CloudNimble.Breakdance.Tests.Roslyn.VisualBasicOnlyAnalyzer: its [DiagnosticAnalyzer] lists Visual Basic but not C#; add LanguageNames.CSharp")
                    .And.Contain("- CloudNimble.Breakdance.Tests.Roslyn.MisdeclaredExtensionCodeFix: its DocumentExtensions entry 'txt' must start with a period");
        }

        [TestMethod]
        public void VerifyExportAttributes_ChecksTheLanguageItIsGiven()
        {
            FluentActions.Invoking(() => VerifyExportAttributes(typeof(ClassNamesGenerator).Assembly, LanguageNames.VisualBasic))
                .Should().Throw<InvalidOperationException>()
                .Which.Message.Should().NotContain("VisualBasicOnlyAnalyzer", "it is exported for Visual Basic")
                    .And.Contain("WorkspacesAnalyzer: it has no [DiagnosticAnalyzer] attribute; add [DiagnosticAnalyzer(LanguageNames.VisualBasic)]");
        }

        #endregion

    }

}
