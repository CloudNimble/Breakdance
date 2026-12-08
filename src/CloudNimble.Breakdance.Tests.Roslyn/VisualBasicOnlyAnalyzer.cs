using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// An analyzer exported for Visual Basic only, which a C# compiler never runs.
    /// </summary>
    /// <remarks>
    /// The export check needs a real attribute to read, so this one carries it. The rules suppressed here are about shipping an
    /// analyzer; this one is a test subject that no compiler loads.
    /// </remarks>
#pragma warning disable RS1004, RS1036, RS1038, RS1041 // A test subject; see the remarks.
    [DiagnosticAnalyzer(LanguageNames.VisualBasic)]
    public sealed class VisualBasicOnlyAnalyzer : DiagnosticAnalyzer
#pragma warning restore RS1004, RS1036, RS1038, RS1041
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [WorkspacesAnalyzer.Rule];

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
