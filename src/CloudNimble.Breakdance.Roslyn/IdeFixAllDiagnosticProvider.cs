using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// Returns the diagnostics Visual Studio's Fix All asks for: those an analyzer declares, and no compiler id.
    /// </summary>
    internal sealed class IdeFixAllDiagnosticProvider : FixAllContext.DiagnosticProvider
    {

        #region Fields

        private readonly ImmutableHashSet<string> _analyzerIds;

        private readonly FixAllContext.DiagnosticProvider _inner;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="IdeFixAllDiagnosticProvider"/> class.
        /// </summary>
        /// <param name="inner">The provider Microsoft built for the test, including compiler diagnostics.</param>
        /// <param name="analyzers">The analyzers whose <see cref="DiagnosticAnalyzer.SupportedDiagnostics"/> Fix All may see.</param>
        public IdeFixAllDiagnosticProvider(FixAllContext.DiagnosticProvider inner, IEnumerable<DiagnosticAnalyzer> analyzers)
        {
            ArgumentNullException.ThrowIfNull(inner);
            ArgumentNullException.ThrowIfNull(analyzers);

            _inner = inner;
            _analyzerIds = analyzers
                .SelectMany(analyzer => analyzer.SupportedDiagnostics)
                .Select(descriptor => descriptor.Id)
                .ToImmutableHashSet(StringComparer.Ordinal);
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken)
        {
            var diagnostics = await _inner.GetAllDiagnosticsAsync(project, cancellationToken).ConfigureAwait(false);
            return ReportedByAnAnalyzer(diagnostics);
        }

        /// <inheritdoc />
        public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
        {
            var diagnostics = await _inner.GetDocumentDiagnosticsAsync(document, cancellationToken).ConfigureAwait(false);
            return ReportedByAnAnalyzer(diagnostics);
        }

        /// <inheritdoc />
        public override async Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
        {
            var diagnostics = await _inner.GetProjectDiagnosticsAsync(project, cancellationToken).ConfigureAwait(false);
            return ReportedByAnAnalyzer(diagnostics);
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Keeps the diagnostics whose ids an analyzer declares.
        /// </summary>
        /// <param name="diagnostics">The diagnostics the inner provider returned.</param>
        /// <returns>The diagnostics Visual Studio would hand to Fix All.</returns>
        internal IEnumerable<Diagnostic> ReportedByAnAnalyzer(IEnumerable<Diagnostic> diagnostics)
        {
            ArgumentNullException.ThrowIfNull(diagnostics);
            return diagnostics.Where(diagnostic => _analyzerIds.Contains(diagnostic.Id));
        }

        #endregion

    }

}
