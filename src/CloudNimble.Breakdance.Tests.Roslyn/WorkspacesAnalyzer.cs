using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// An analyzer that touches a Microsoft.CodeAnalysis.Workspaces type when it runs, which works in the IDE and fails in the
    /// command-line compiler.
    /// </summary>
    /// <remarks>
    /// It has no <c>[DiagnosticAnalyzer]</c> attribute, like the generators here, so no compiler loads it and the export check
    /// has a type to report.
    /// </remarks>
#pragma warning disable RS1001 // Deliberately not exported; see the remarks.
    public sealed class WorkspacesAnalyzer : DiagnosticAnalyzer
#pragma warning restore RS1001
    {

        #region Fields

        /// <summary>
        /// The diagnostic the analyzer declares; it never reports it.
        /// </summary>
#pragma warning disable RS2008 // A test subject, not a shipped analyzer: it has no release to track.
        public static readonly DiagnosticDescriptor Rule = new("WORKSPACES1", "Workspaces", "Never reported", "Test", DiagnosticSeverity.Warning, isEnabledByDefault: true);
#pragma warning restore RS2008

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            // Compiling this callback loads Microsoft.CodeAnalysis.Workspaces, as reading any of its options or services would.
            context.RegisterCompilationAction(compilation => _ = typeof(Workspace).Name);
        }

        #endregion

    }

}
