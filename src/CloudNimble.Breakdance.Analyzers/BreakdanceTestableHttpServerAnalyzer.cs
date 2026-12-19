using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports a synchronous caller of <c>AspNetCoreTestHelpers.GetTestableHttpServer</c> (BREAK7005).
    /// </summary>
    /// <remarks>
    /// An <c>async</c> caller is reported by the compiler as BREAK7004, from
    /// <c>[Obsolete(DiagnosticId = "BREAK7004")]</c>. This analyzer reports the synchronous caller instead, because
    /// making that caller <c>async</c> changes its signature.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceTestableHttpServerAnalyzer : DiagnosticAnalyzer
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.TestableHttpServerSyncCaller);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var helper = start.Compilation.GetTypeByMetadataName(TestableHttpServerCalls.HelperMetadataName);
                if (helper is null)
                {
                    return;
                }

                start.RegisterSyntaxNodeAction(node => Report(node, helper), SyntaxKind.InvocationExpression);
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reports BREAK7005 when <paramref name="context"/> is a synchronous caller outside the helper type.
        /// </summary>
        /// <param name="context">The invocation.</param>
        /// <param name="helper">The helper type.</param>
        private static void Report(SyntaxNodeAnalysisContext context, INamedTypeSymbol helper)
        {
            if (context.Node is not InvocationExpressionSyntax invocation
                || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
                || !TestableHttpServerCalls.IsSyncOverload(method, helper))
            {
                return;
            }

            var enclosing = context.SemanticModel.GetEnclosingSymbol(invocation.SpanStart, context.CancellationToken);
            for (var type = enclosing?.ContainingType; type is not null; type = type.ContainingType)
            {
                if (SymbolEqualityComparer.Default.Equals(type, helper))
                {
                    return;
                }
            }

            var callable = TestableHttpServerCalls.EnclosingCallable(invocation);
            if (callable is not null && TestableHttpServerCalls.IsAsync(callable))
            {
                return;
            }

            var name = invocation.Expression switch
            {
                MemberAccessExpressionSyntax access => access.Name,
                MemberBindingExpressionSyntax binding => binding.Name,
                _ => invocation.Expression,
            };
            context.ReportDiagnostic(Diagnostic.Create(
                BreakdanceDiagnostics.TestableHttpServerSyncCaller,
                name.GetLocation(),
                TestableHttpServerCalls.CallerName(invocation)));
        }

        #endregion

    }

}
