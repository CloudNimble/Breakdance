using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Returns Breakdance's compiler diagnostics and analyzer diagnostics for a Fix All.
    /// </summary>
    /// <remarks>
    /// The upgrade is the host here, and it is not Visual Studio. A compiler id such as <c>BREAK7000</c> is included, because
    /// the command has to apply that fix. <c>BatchFixer</c> ignores ids the code fix does not declare.
    /// </remarks>
    internal sealed class BreakdanceFixAllDiagnosticProvider : FixAllContext.DiagnosticProvider
    {

        #region Fields

        private readonly ImmutableArray<DiagnosticAnalyzer> _analyzers;

        private readonly ConcurrentDictionary<ProjectId, Task<IReadOnlyList<Diagnostic>>> _cache = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceFixAllDiagnosticProvider"/> class.
        /// </summary>
        /// <param name="analyzers">The Breakdance analyzers.</param>
        public BreakdanceFixAllDiagnosticProvider(IEnumerable<DiagnosticAnalyzer> analyzers)
        {
            _analyzers = analyzers is null ? [] : analyzers.ToImmutableArray();
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            DiagnosticsAsync(project, cancellationToken).ContinueWith(task => (IEnumerable<Diagnostic>)task.Result, cancellationToken, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        /// <inheritdoc />
        public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
        {
            var tree = await document.GetSyntaxTreeAsync(cancellationToken).ConfigureAwait(false);
            var diagnostics = await DiagnosticsAsync(document.Project, cancellationToken).ConfigureAwait(false);
            return diagnostics.Where(diagnostic => diagnostic.Location.SourceTree == tree);
        }

        /// <inheritdoc />
        public override async Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
        {
            var diagnostics = await DiagnosticsAsync(project, cancellationToken).ConfigureAwait(false);
            return diagnostics.Where(diagnostic => diagnostic.Location.SourceTree is null);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Compiler and analyzer diagnostics whose id starts with <c>BREAK</c>.
        /// </summary>
        /// <param name="project">The project to analyze.</param>
        /// <param name="cancellationToken">A token that cancels the analysis.</param>
        /// <returns>The diagnostics.</returns>
        private Task<IReadOnlyList<Diagnostic>> DiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            _cache.GetOrAdd(project.Id, _ => AnalyzeAsync(project, cancellationToken));

        /// <summary>
        /// Runs the compiler and <see cref="_analyzers"/> on <paramref name="project"/>.
        /// </summary>
        /// <param name="project">The project to analyze.</param>
        /// <param name="cancellationToken">A token that cancels the analysis.</param>
        /// <returns>The Breakdance diagnostics.</returns>
        private async Task<IReadOnlyList<Diagnostic>> AnalyzeAsync(Project project, CancellationToken cancellationToken)
        {
            var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            if (compilation is null)
            {
                return [];
            }

            var compiler = compilation.GetDiagnostics();
            if (_analyzers.IsDefaultOrEmpty)
            {
                return compiler.Where(IsBreakdance).ToList();
            }

            var analyzed = await compilation.WithAnalyzers(_analyzers, project.AnalyzerOptions).GetAnalyzerDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
            return compiler.Concat(analyzed).Where(IsBreakdance).ToList();
        }

        /// <summary>
        /// Whether <paramref name="diagnostic"/> is one of Breakdance's ids.
        /// </summary>
        /// <param name="diagnostic">The diagnostic.</param>
        /// <returns><see langword="true"/> when the id starts with <c>BREAK</c>.</returns>
        private static bool IsBreakdance(Diagnostic diagnostic) =>
            diagnostic.Id.StartsWith("BREAK", StringComparison.Ordinal);

        #endregion

    }

}
