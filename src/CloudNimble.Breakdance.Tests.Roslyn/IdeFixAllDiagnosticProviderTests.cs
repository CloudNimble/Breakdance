using System;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="IdeFixAllDiagnosticProvider"/>.
    /// </summary>
    [TestClass]
    public class IdeFixAllDiagnosticProviderTests
    {

        #region Public Methods

        /// <summary>
        /// A diagnostic whose id an analyzer declares is kept, and a compiler id is dropped.
        /// </summary>
        [TestMethod]
        public void ReportedByAnAnalyzer_KeepsTheAnalyzerId_AndDropsTheCompilerId()
        {
            var provider = new IdeFixAllDiagnosticProvider(new FixedDiagnostics(), [new OneRuleAnalyzer()]);
            var kept = Diagnostic.Create(OneRuleAnalyzer.Rule, Location.None);
            var dropped = Diagnostic.Create("BREAK7000", "Test", "compiler", DiagnosticSeverity.Warning, DiagnosticSeverity.Warning, true, 4);

            provider.ReportedByAnAnalyzer([kept, dropped]).Should().ContainSingle().Which.Id.Should().Be("TEST0001");
        }

        /// <summary>
        /// An empty set stays empty, and a missing set is rejected.
        /// </summary>
        [TestMethod]
        public void ReportedByAnAnalyzer_WhenTheSetIsEmptyOrMissing_ReturnsEmptyOrThrows()
        {
            var provider = new IdeFixAllDiagnosticProvider(new FixedDiagnostics(), [new OneRuleAnalyzer()]);

            provider.ReportedByAnAnalyzer([]).Should().BeEmpty();
            FluentActions.Invoking(() => provider.ReportedByAnAnalyzer(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// A missing inner provider or analyzer list is rejected.
        /// </summary>
        [TestMethod]
        public void Constructor_WhenAnArgumentIsMissing_Throws()
        {
            FluentActions.Invoking(() => new IdeFixAllDiagnosticProvider(null, [])).Should().Throw<ArgumentNullException>();
            FluentActions.Invoking(() => new IdeFixAllDiagnosticProvider(new FixedDiagnostics(), null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// Document, project, and solution queries return only the analyzer id.
        /// </summary>
        [TestMethod]
        public async Task Queries_ReturnOnlyTheAnalyzerId()
        {
            var inner = new FixedDiagnostics(
                Diagnostic.Create(OneRuleAnalyzer.Rule, Location.None),
                Diagnostic.Create("BREAK7000", "Test", "compiler", DiagnosticSeverity.Warning, DiagnosticSeverity.Warning, true, 4));
            var provider = new IdeFixAllDiagnosticProvider(inner, [new OneRuleAnalyzer()]);
            using var workspace = new AdhocWorkspace();
            var project = workspace.AddProject("P", LanguageNames.CSharp);
            var document = workspace.AddDocument(project.Id, "A.cs", SourceText.From("class A { }"));

            (await provider.GetAllDiagnosticsAsync(project, CancellationToken.None)).Should().ContainSingle().Which.Id.Should().Be("TEST0001");
            (await provider.GetDocumentDiagnosticsAsync(document, CancellationToken.None)).Should().ContainSingle().Which.Id.Should().Be("TEST0001");
            (await provider.GetProjectDiagnosticsAsync(project, CancellationToken.None)).Should().ContainSingle().Which.Id.Should().Be("TEST0001");
        }

        #endregion

    }

}
