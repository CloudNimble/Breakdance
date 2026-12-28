using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports baseline generator methods that Breakdance cannot call, and those whose return value it throws away.
    /// </summary>
    /// <remarks>
    /// The source generator leaves the methods it cannot call out of the generated code, so without this analyzer they would
    /// never run and nothing would say why. The rules are <see cref="BaselineMethodParameters"/> and <see cref="BaselineMethodTarget"/>.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceBaselineAnalyzer : DiagnosticAnalyzer
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
            BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial,
            BreakdanceDiagnostics.BaselineMethodInaccessible,
            BreakdanceDiagnostics.BaselineMethodReturnsValue,
            BreakdanceDiagnostics.BaselineMethodTypeNotCreatable,
            BreakdanceDiagnostics.UnsupportedBaselineParameters);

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

                var reportedTypes = new ConcurrentDictionary<INamedTypeSymbol, byte>(SymbolEqualityComparer.Default);
                start.RegisterSymbolAction(symbolContext => AnalyzeMethod(symbolContext, attributes!, reportedTypes), SymbolKind.Method);
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reports what keeps the generated code from calling a method marked with a baseline attribute (BREAK1000, BREAK1100,
        /// BREAK1101), a return value it would throw away (BREAK1001), and a declaring type that is not <c>partial</c>
        /// (BREAK1102).
        /// </summary>
        /// <param name="context">The symbol analysis context for one method.</param>
        /// <param name="attributes">The baseline attribute types present in the compilation.</param>
        /// <param name="reportedTypes">The declaring types already reported as BREAK1102 in this compilation.</param>
        private static void AnalyzeMethod(
            SymbolAnalysisContext context,
            ImmutableArray<INamedTypeSymbol> attributes,
            ConcurrentDictionary<INamedTypeSymbol, byte> reportedTypes)
        {
            // Runs for every method in the compilation, so the attribute check avoids LINQ and its closure.
            var method = (IMethodSymbol)context.Symbol;
            if (!HasBaselineAttribute(method, attributes))
            {
                return;
            }

            var name = $"{method.ContainingType.Name}.{method.Name}";
            var location = method.Locations.FirstOrDefault();

            if (!BaselineMethodParameters.TryGetArguments(method, out _, out var problem))
            {
                context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.UnsupportedBaselineParameters, location, name, problem));
            }

            if (!BaselineMethodTarget.CanCall(method, out var descriptor, out var arguments))
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor!, location, [name, .. arguments]));
            }

            if (BaselineMethodTarget.ReturnsUnusedValue(method, out var returnType, out var fix))
            {
                context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.BaselineMethodReturnsValue, location, name, returnType, fix));
            }

            ReportNonPartialContainingTypes(context, method, reportedTypes);
        }

        /// <summary>
        /// Reports BREAK1102 on each non-partial, non-static, non-file-local type that contains
        /// <paramref name="method"/>, once per type.
        /// </summary>
        /// <param name="context">The symbol analysis context for the baseline method.</param>
        /// <param name="method">The method marked with a baseline attribute.</param>
        /// <param name="reportedTypes">The declaring types already reported as BREAK1102 in this compilation.</param>
        private static void ReportNonPartialContainingTypes(
            SymbolAnalysisContext context,
            IMethodSymbol method,
            ConcurrentDictionary<INamedTypeSymbol, byte> reportedTypes)
        {
            for (var type = method.ContainingType; type is not null; type = type.ContainingType)
            {
                if (type.IsStatic || type.IsFileLocal || BreakdanceBaselineGenerator.IsPartialDeclaration(type) || !reportedTypes.TryAdd(type, 0))
                {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(
                    BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial,
                    type.Locations.FirstOrDefault(),
                    type.Name));
            }
        }

        /// <summary>
        /// Determines whether a method is marked with one of the baseline attributes.
        /// </summary>
        /// <param name="method">The method to check.</param>
        /// <param name="attributes">The baseline attribute types present in the compilation.</param>
        /// <returns>
        /// <see langword="true"/> if one of the method's attributes is a baseline attribute; otherwise, <see langword="false"/>.
        /// </returns>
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
