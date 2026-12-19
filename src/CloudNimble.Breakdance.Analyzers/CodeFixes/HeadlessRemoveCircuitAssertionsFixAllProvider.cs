using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Removes every Circuit assertion statement in the Fix All scope in one edit per document.
    /// </summary>
    /// <remarks>
    /// <c>BatchFixer</c> merges two removals in the same method and keeps one of them.
    /// </remarks>
    internal sealed class HeadlessRemoveCircuitAssertionsFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly HeadlessRemoveCircuitAssertionsFixAllProvider Instance = new();

        /// <summary>
        /// The stub and package type the assertions are invoked on.
        /// </summary>
        private const string CircuitAssertionsTypeName = "CloudNimble.Breakdance.Blazor.Headless.CircuitAssertions";

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="HeadlessRemoveCircuitAssertionsFixAllProvider"/> class.
        /// </summary>
        private HeadlessRemoveCircuitAssertionsFixAllProvider()
        {
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override async Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext)
        {
            var documents = fixAllContext.Scope switch
            {
                FixAllScope.Document when fixAllContext.Document is { } document => [document],
                FixAllScope.Project => fixAllContext.Project.Documents,
                FixAllScope.Solution => fixAllContext.Solution.Projects.SelectMany(project => project.Documents),
                _ => [],
            };
            var solution = fixAllContext.Solution;
            foreach (var documentId in documents.Select(document => document.Id))
            {
                var document = solution.GetDocument(documentId);
                if (document is null
                    || await document.GetSyntaxRootAsync(fixAllContext.CancellationToken).ConfigureAwait(false) is not { } root
                    || await document.GetSemanticModelAsync(fixAllContext.CancellationToken).ConfigureAwait(false) is not { } model)
                {
                    continue;
                }

                var circuit = model.Compilation.GetTypeByMetadataName(CircuitAssertionsTypeName);
                if (circuit is null)
                {
                    continue;
                }

                var statements = new List<StatementSyntax>();
                foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (model.GetSymbolInfo(invocation, fixAllContext.CancellationToken).Symbol is not IMethodSymbol method
                        || !SymbolEqualityComparer.Default.Equals(method.ContainingType, circuit))
                    {
                        continue;
                    }

                    if (invocation.FirstAncestorOrSelf<StatementSyntax>() is { } statement && !statements.Contains(statement))
                    {
                        statements.Add(statement);
                    }
                }

                if (statements.Count == 0)
                {
                    continue;
                }

                solution = solution.WithDocumentSyntaxRoot(
                    documentId,
                    root.RemoveNodes(statements, SyntaxRemoveOptions.KeepNoTrivia)!);
            }

            return CodeAction.Create(
                HeadlessRemoveCircuitAssertionsCodeFixProvider.Title,
                _ => Task.FromResult(solution),
                HeadlessRemoveCircuitAssertionsCodeFixProvider.Title);
        }

        #endregion

    }

}
