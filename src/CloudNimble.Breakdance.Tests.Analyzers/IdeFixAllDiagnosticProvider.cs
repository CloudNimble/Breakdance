using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Returns the diagnostics of the given analyzers, and never a compiler diagnostic whose id is not <c>CS</c>.
    /// </summary>
    /// <remarks>
    /// Visual Studio's Fix All asks only the analyzers that declare the id. A compiler id such as <c>BREAK7000</c>, reported
    /// from <c>[Obsolete(DiagnosticId = ...)]</c>, is therefore absent here, which is the host <c>BatchFixer</c> sees.
    /// </remarks>
    public sealed class IdeFixAllDiagnosticProvider : FixAllContext.DiagnosticProvider
    {

        #region Fields

        private readonly ImmutableArray<DiagnosticAnalyzer> _analyzers;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="IdeFixAllDiagnosticProvider"/> class.
        /// </summary>
        /// <param name="analyzers">The analyzers whose diagnostics Fix All is allowed to see.</param>
        public IdeFixAllDiagnosticProvider(IEnumerable<DiagnosticAnalyzer> analyzers)
        {
            _analyzers = analyzers?.ToImmutableArray() ?? [];
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken)
        {
            var diagnostics = await AnalyzeAsync(project, cancellationToken).ConfigureAwait(false);
            return diagnostics;
        }

        /// <inheritdoc />
        public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
        {
            var tree = await document.GetSyntaxTreeAsync(cancellationToken).ConfigureAwait(false);
            var diagnostics = await AnalyzeAsync(document.Project, cancellationToken).ConfigureAwait(false);
            return diagnostics.Where(diagnostic => diagnostic.Location.SourceTree == tree);
        }

        /// <inheritdoc />
        public override async Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
        {
            var diagnostics = await AnalyzeAsync(project, cancellationToken).ConfigureAwait(false);
            return diagnostics.Where(diagnostic => diagnostic.Location.SourceTree is null);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Runs <see cref="_analyzers"/> on <paramref name="project"/>.
        /// </summary>
        /// <param name="project">The project to analyze.</param>
        /// <param name="cancellationToken">A token that cancels the analysis.</param>
        /// <returns>The analyzers' diagnostics. Compiler diagnostics are not included.</returns>
        private async Task<IReadOnlyList<Diagnostic>> AnalyzeAsync(Project project, CancellationToken cancellationToken)
        {
            if (_analyzers.IsDefaultOrEmpty)
            {
                return [];
            }

            var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            if (compilation is null)
            {
                return [];
            }

            return await compilation.WithAnalyzers(_analyzers, project.AnalyzerOptions)
                .GetAnalyzerDiagnosticsAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion

    }

}
