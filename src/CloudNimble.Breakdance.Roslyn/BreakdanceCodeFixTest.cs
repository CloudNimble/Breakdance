using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// A code fix test that runs on the compiler host and the IDE host.
    /// </summary>
    /// <typeparam name="TAnalyzer">The type of the analyzer that reports the diagnostics.</typeparam>
    /// <typeparam name="TCodeFix">The type of the code fix under test.</typeparam>
    /// <remarks>
    /// <see cref="Hosts"/> selects the passes. The default is both. One <c>RunAsync</c> runs each selected pass, and a failure
    /// on the IDE pass is reported with the text <c>IDE</c>. The lightbulb path is unchanged. Fix All on the IDE pass sees
    /// only diagnostics an analyzer declares.
    /// </remarks>
    public class BreakdanceCodeFixTest<TAnalyzer, TCodeFix> : CSharpCodeFixTest<TAnalyzer, TCodeFix, DefaultVerifier>
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TCodeFix : CodeFixProvider, new()
    {

        #region Fields

        private CodeFixHost _host;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the hosts <c>RunAsync</c> runs. The default is <see cref="CodeFixHost.Compiler"/> and <see cref="CodeFixHost.Ide"/>.
        /// </summary>
        /// <value>The hosts to run.</value>
        public CodeFixHost Hosts { get; set; } = CodeFixHost.Compiler | CodeFixHost.Ide;

        #endregion

        #region Protected Methods

        /// <inheritdoc />
        protected override FixAllContext CreateFixAllContext(
            Document document,
            TextSpan? diagnosticSpan,
            Project project,
            CodeFixProvider codeFixProvider,
            FixAllScope scope,
            string codeActionEquivalenceKey,
            IEnumerable<string> diagnosticIds,
            DiagnosticSeverity minimumSeverity,
            FixAllContext.DiagnosticProvider fixAllDiagnosticProvider,
            CancellationToken cancellationToken)
        {
            var provider = _host == CodeFixHost.Ide
                ? new IdeFixAllDiagnosticProvider(fixAllDiagnosticProvider, GetDiagnosticAnalyzers())
                : fixAllDiagnosticProvider;
            return base.CreateFixAllContext(
                document,
                diagnosticSpan,
                project,
                codeFixProvider,
                scope,
                codeActionEquivalenceKey,
                diagnosticIds,
                minimumSeverity,
                provider,
                cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task RunImplAsync(CancellationToken cancellationToken)
        {
            if (Hosts.HasFlag(CodeFixHost.Compiler))
            {
                _host = CodeFixHost.Compiler;
                await base.RunImplAsync(cancellationToken).ConfigureAwait(false);
            }

            if (Hosts.HasFlag(CodeFixHost.Ide))
            {
                _host = CodeFixHost.Ide;
                try
                {
                    await base.RunImplAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    throw new InvalidOperationException("IDE " + exception.Message, exception);
                }
            }
        }

        #endregion

    }

}
