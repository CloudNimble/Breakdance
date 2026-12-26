using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// An analyzer that declares one diagnostic and reports nothing.
    /// </summary>
    /// <remarks>
    /// It has no <c>[DiagnosticAnalyzer]</c> attribute. The test constructs it, and no compiler loads it.
    /// </remarks>
#pragma warning disable RS1001 // Deliberately not exported; see the remarks.
    internal sealed class OneRuleAnalyzer : DiagnosticAnalyzer
#pragma warning restore RS1001
    {

        #region Fields

        /// <summary>
        /// The one rule this analyzer declares.
        /// </summary>
#pragma warning disable RS2008 // A test subject, not a shipped analyzer: it has no release to track.
        internal static readonly DiagnosticDescriptor Rule = new("TEST0001", "Test", "Test", "Test", DiagnosticSeverity.Warning, true);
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
        }

        #endregion

    }

}
