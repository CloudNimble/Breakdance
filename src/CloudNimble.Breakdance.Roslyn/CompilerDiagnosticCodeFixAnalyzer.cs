using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// An analyzer that reports nothing, for a code fix whose diagnostic comes from the compiler.
    /// </summary>
    /// <remarks>
    /// <see cref="BreakdanceRoslynTestBase.CreateCodeFixTest{TCodeFix}"/> uses this type. A compiler id is absent from
    /// <see cref="SupportedDiagnostics"/>, so the IDE host does not hand it to Fix All. The type is public because it is
    /// the analyzer argument of that method's return type.
    /// </remarks>
#pragma warning disable RS1001, RS1036, RS1038, RS1041 // A test analyzer; no compiler loads it.
    public sealed class CompilerDiagnosticCodeFixAnalyzer : DiagnosticAnalyzer
#pragma warning restore RS1001, RS1036, RS1038, RS1041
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
