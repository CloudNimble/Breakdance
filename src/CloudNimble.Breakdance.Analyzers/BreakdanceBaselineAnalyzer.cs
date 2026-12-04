using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports baseline generator methods that Breakdance cannot call.
    /// </summary>
    /// <remarks>
    /// The source generator leaves such methods out of the generated code, so without this analyzer they would never run and
    /// nothing would say why. The rule is <see cref="BaselineMethodParameters"/>.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceBaselineAnalyzer : DiagnosticAnalyzer
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(BreakdanceDiagnostics.UnsupportedBaselineParameters);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            context.RegisterCompilationStartAction(static start =>
            {
                var attributes = new[]
                {
                    start.Compilation.GetTypeByMetadataName(BreakdanceBaselineGenerator.BaselineAttributeName),
                    start.Compilation.GetTypeByMetadataName(BreakdanceBaselineGenerator.ManifestGeneratorAttributeName),
                }.Where(attribute => attribute is not null).ToImmutableArray();

                if (attributes.IsEmpty)
                {
                    return;
                }

                start.RegisterSymbolAction(symbolContext => AnalyzeMethod(symbolContext, attributes!), SymbolKind.Method);
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reports BREAK1000 when a method marked with a baseline attribute has parameters Breakdance cannot supply.
        /// </summary>
        /// <param name="context">The symbol analysis context for one method.</param>
        /// <param name="attributes">The baseline attribute types present in the compilation.</param>
        private static void AnalyzeMethod(SymbolAnalysisContext context, ImmutableArray<INamedTypeSymbol> attributes)
        {
            // Runs for every method in the compilation, so the attribute check avoids LINQ and its closure.
            var method = (IMethodSymbol)context.Symbol;
            if (!HasBaselineAttribute(method, attributes) || BaselineMethodParameters.TryGetArguments(method, out _, out var problem))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                BreakdanceDiagnostics.UnsupportedBaselineParameters,
                method.Locations.FirstOrDefault(),
                $"{method.ContainingType.Name}.{method.Name}",
                problem));
        }

        /// <summary>
        /// Whether a method is marked with one of the baseline attributes.
        /// </summary>
        /// <param name="method">The method to check.</param>
        /// <param name="attributes">The baseline attribute types present in the compilation.</param>
        /// <returns><see langword="true"/> when one of the method's attributes is a baseline attribute.</returns>
        private static bool HasBaselineAttribute(IMethodSymbol method, ImmutableArray<INamedTypeSymbol> attributes)
        {
            foreach (var attribute in method.GetAttributes())
            {
                foreach (var baselineAttribute in attributes)
                {
                    if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, baselineAttribute))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        #endregion

    }

}
