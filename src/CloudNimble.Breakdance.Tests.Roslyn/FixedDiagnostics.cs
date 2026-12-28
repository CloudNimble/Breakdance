using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A diagnostic provider that returns a fixed set.
    /// </summary>
    internal sealed class FixedDiagnostics : FixAllContext.DiagnosticProvider
    {

        #region Fields

        private readonly Diagnostic[] _diagnostics;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="FixedDiagnostics"/> class.
        /// </summary>
        /// <param name="diagnostics">The diagnostics to return.</param>
        public FixedDiagnostics(params Diagnostic[] diagnostics)
        {
            ArgumentNullException.ThrowIfNull(diagnostics);
            _diagnostics = diagnostics;
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(_diagnostics);

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(_diagnostics);

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(_diagnostics);

        #endregion

    }

}
