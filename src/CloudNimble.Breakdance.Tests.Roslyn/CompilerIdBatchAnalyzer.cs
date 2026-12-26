using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// An analyzer that reports nothing. A compiler id such as <c>BDHOST0001</c> comes from <c>[Obsolete]</c>, not from an analyzer.
    /// </summary>
    /// <remarks>
    /// It has no <c>[DiagnosticAnalyzer]</c> attribute. The code-fix test constructs it, and no compiler loads it.
    /// </remarks>
#pragma warning disable RS1001 // Deliberately not exported; see the remarks.
    internal sealed class CompilerIdBatchAnalyzer : DiagnosticAnalyzer
#pragma warning restore RS1001
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [];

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
