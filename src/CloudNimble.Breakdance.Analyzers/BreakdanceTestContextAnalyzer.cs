using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports a Breakdance test class that redeclares MSTest's <c>TestContext</c> (BREAK5400) and a use of that type as an
    /// instance (BREAK5401).
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceTestContextAnalyzer : DiagnosticAnalyzer
    {

        #region Fields

        /// <summary>
        /// MSTest's context type.
        /// </summary>
        private const string TestContextTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.TestContext";

        /// <summary>
        /// The test base a redeclared property is reported on.
        /// </summary>
        private const string BreakdanceTestBaseTypeName = "CloudNimble.Breakdance.Assemblies.BreakdanceTestBase";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.TestContextProperty, BreakdanceDiagnostics.TestContextInstanceAccess);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var testContext = start.Compilation.GetTypeByMetadataName(TestContextTypeName);
                var testBase = start.Compilation.GetTypeByMetadataName(BreakdanceTestBaseTypeName);
                if (testContext is null)
                {
                    return;
                }

                start.RegisterSyntaxNodeAction(
                    node => ReportProperty(node, testContext, testBase),
                    SyntaxKind.PropertyDeclaration);
                start.RegisterSyntaxNodeAction(
                    node => ReportInstanceAccess(node, testContext),
                    SyntaxKind.SimpleMemberAccessExpression);
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reports BREAK5401 when <c>TestContext.Member</c> binds <c>TestContext</c> to MSTest's type and the member is an instance member.
        /// </summary>
        private static void ReportInstanceAccess(SyntaxNodeAnalysisContext context, INamedTypeSymbol testContext)
        {
            if (context.Node is not MemberAccessExpressionSyntax access)
            {
                return;
            }

            var model = context.SemanticModel;
            var memberInfo = model.GetSymbolInfo(access, context.CancellationToken);
            var member = memberInfo.Symbol ?? memberInfo.CandidateSymbols.FirstOrDefault();
            if (model.GetSymbolInfo(access.Expression, context.CancellationToken).Symbol is not INamedTypeSymbol type
                || !SymbolEqualityComparer.Default.Equals(type, testContext)
                || member is not { IsStatic: false }
                || !SymbolEqualityComparer.Default.Equals(member.ContainingType, testContext))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.TestContextInstanceAccess, access.GetLocation(), access.ToString()));
        }

        /// <summary>
        /// Reports BREAK5400 when a class derived from <c>BreakdanceTestBase</c> declares a property of MSTest's <c>TestContext</c>.
        /// </summary>
        private static void ReportProperty(SyntaxNodeAnalysisContext context, INamedTypeSymbol testContext, INamedTypeSymbol? testBase)
        {
            if (testBase is null || context.Node is not PropertyDeclarationSyntax property)
            {
                return;
            }

            var model = context.SemanticModel;
            if (model.GetDeclaredSymbol(property, context.CancellationToken) is not IPropertySymbol symbol
                || !SymbolEqualityComparer.Default.Equals(symbol.Type, testContext)
                || symbol.ContainingType is not { } containing
                || !DerivesFrom(containing, testBase))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                BreakdanceDiagnostics.TestContextProperty,
                property.Identifier.GetLocation(),
                containing.Name));
        }

        /// <summary>
        /// Whether <paramref name="type"/> derives from <paramref name="root"/> at any depth.
        /// </summary>
        private static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol root)
        {
            for (var current = type.BaseType; current is not null; current = current.BaseType)
            {
                if (SymbolEqualityComparer.Default.Equals(current, root))
                {
                    return true;
                }
            }

            return false;
        }

        #endregion

    }

}
