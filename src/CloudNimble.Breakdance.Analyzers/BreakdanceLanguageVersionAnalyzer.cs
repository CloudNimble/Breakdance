using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports a project that compiles with a C# version older than the one Breakdance requires (BREAK0400).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Breakdance's generated code and helpers may use any language feature up to <see cref="MinimumLanguageVersion"/>, so a
    /// project that compiles with an older version, such as a .NET Framework project left at its C# 7.3 default, is told
    /// once, with a code fix that sets the project's <c>LangVersion</c>.
    /// </para>
    /// <para>
    /// The problem belongs to the project, not to a file, but a code fix is only offered for a diagnostic in a document. The
    /// diagnostic is therefore reported once, on the first token of the first source file by path that is not generated
    /// (<see cref="GeneratedCode.FindAnchor"/>).
    /// </para>
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceLanguageVersionAnalyzer : DiagnosticAnalyzer
    {

        #region Fields

        /// <summary>
        /// The oldest C# version Breakdance supports, as its major version number.
        /// </summary>
        /// <remarks>
        /// Change this one value to raise the minimum. Roslyn numbers <see cref="LanguageVersion"/> as the major version
        /// times 100 (C# 14 is 1400), so the comparison works even on a Roslyn that has no named value for the version yet.
        /// </remarks>
        public const int MinimumLanguageVersion = 14;

        #endregion

        #region Properties

        /// <summary>
        /// Gets <see cref="MinimumLanguageVersion"/> as a <see cref="LanguageVersion"/>.
        /// </summary>
        public static LanguageVersion Minimum { get; } = (LanguageVersion)(MinimumLanguageVersion * 100);

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(BreakdanceDiagnostics.LanguageVersionTooLow);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            context.RegisterCompilationStartAction(static start =>
            {
                if (start.Compilation is not CSharpCompilation { LanguageVersion: var version } || version >= Minimum)
                {
                    return;
                }

                var anchor = GeneratedCode.FindAnchor(start.Compilation, start.Options.AnalyzerConfigOptionsProvider);
                if (anchor is null)
                {
                    return;
                }

                start.RegisterSyntaxTreeAction(treeContext =>
                {
                    if (treeContext.Tree != anchor)
                    {
                        return;
                    }

                    treeContext.ReportDiagnostic(Diagnostic.Create(
                        BreakdanceDiagnostics.LanguageVersionTooLow,
                        GeneratedCode.GetAnchorLocation(treeContext.Tree, treeContext.CancellationToken),
                        version.ToDisplayString(),
                        MinimumLanguageVersion));
                });
            });
        }

        #endregion

    }

}
