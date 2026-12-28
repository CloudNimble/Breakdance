using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="FixedDiagnostics"/>.
    /// </summary>
    [TestClass]
    public class FixedDiagnosticsTests
    {

        #region Public Methods

        /// <summary>
        /// Every query returns the diagnostics the provider was given.
        /// </summary>
        [TestMethod]
        public async Task Queries_ReturnTheFixedDiagnostics()
        {
            var diagnostic = Diagnostic.Create("TEST0001", "Test", "Test", DiagnosticSeverity.Warning, DiagnosticSeverity.Warning, true, 4);
            var provider = new FixedDiagnostics(diagnostic);
            using var workspace = new AdhocWorkspace();
            var project = workspace.AddProject("P", LanguageNames.CSharp);
            var document = workspace.AddDocument(project.Id, "A.cs", SourceText.From("class A { }"));

            (await provider.GetAllDiagnosticsAsync(project, CancellationToken.None)).Should().ContainSingle().Which.Id.Should().Be("TEST0001");
            (await provider.GetDocumentDiagnosticsAsync(document, CancellationToken.None)).Should().ContainSingle().Which.Id.Should().Be("TEST0001");
            (await provider.GetProjectDiagnosticsAsync(project, CancellationToken.None)).Should().ContainSingle().Which.Id.Should().Be("TEST0001");
        }

        /// <summary>
        /// An empty set stays empty, and a missing set is rejected.
        /// </summary>
        [TestMethod]
        public async Task Constructor_WhenTheSetIsEmptyOrMissing_ReturnsEmptyOrThrows()
        {
            var provider = new FixedDiagnostics();
            using var workspace = new AdhocWorkspace();
            var project = workspace.AddProject("P", LanguageNames.CSharp);

            (await provider.GetAllDiagnosticsAsync(project, CancellationToken.None)).Should().BeEmpty();
            FluentActions.Invoking(() => new FixedDiagnostics(null)).Should().Throw<ArgumentNullException>();
        }

        #endregion

    }

}
