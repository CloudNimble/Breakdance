using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports classes that derive from <c>BreakdanceMSTestBase</c> (BREAK7001), on the base class, where the code fix replaces it.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceMSTestBaseAnalyzer : DiagnosticAnalyzer
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(BreakdanceDiagnostics.LegacyMSTestBase);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(static start =>
            {
                if (start.Compilation.GetTypeByMetadataName("CloudNimble.Breakdance.Extensions.MSTest2.BreakdanceMSTestBase") is not { } legacyBase)
                {
                    return;
                }

                start.RegisterSyntaxNodeAction(node =>
                {
                    if (node.Node is SimpleBaseTypeSyntax { Type: var type, Parent.Parent: ClassDeclarationSyntax declaration }
                        && SymbolEqualityComparer.Default.Equals(node.SemanticModel.GetTypeInfo(type, node.CancellationToken).Type, legacyBase))
                    {
                        node.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.LegacyMSTestBase, type.GetLocation(), declaration.Identifier.ValueText));
                    }
                }, SyntaxKind.SimpleBaseType);
            });
        }

        #endregion

    }

}
