using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Returns no diagnostics, which is what Visual Studio gives Fix All for an id the compiler reports from
    /// <c>[Obsolete(DiagnosticId = ...)]</c>.
    /// </summary>
    /// <remarks>
    /// Visual Studio only asks the analyzers that declare the id, and the compiler's own analyzer declares <c>CS</c> ids only.
    /// </remarks>
    public sealed class EmptyFixAllDiagnosticProvider : FixAllContext.DiagnosticProvider
    {

        #region Public Methods

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>([]);

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>([]);

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>([]);

        #endregion

    }

}
