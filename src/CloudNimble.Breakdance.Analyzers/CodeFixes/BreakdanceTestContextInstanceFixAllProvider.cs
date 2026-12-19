using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Rewrites every MSTest <c>TestContext</c> instance access in the Fix All scope.
    /// </summary>
    /// <remarks>
    /// Two replacements in one method overlap, so <c>BatchFixer</c> would keep one of them.
    /// </remarks>
    internal sealed class BreakdanceTestContextInstanceFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly BreakdanceTestContextInstanceFixAllProvider Instance = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceTestContextInstanceFixAllProvider"/> class.
        /// </summary>
        private BreakdanceTestContextInstanceFixAllProvider()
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
            foreach (var documentId in documents.Select(document => document.Id).ToList())
            {
                var document = solution.GetDocument(documentId);
                if (document is null
                    || await document.GetSyntaxRootAsync(fixAllContext.CancellationToken).ConfigureAwait(false) is not { } root
                    || await document.GetSemanticModelAsync(fixAllContext.CancellationToken).ConfigureAwait(false) is not { } model)
                {
                    continue;
                }

                var testContext = model.Compilation.GetTypeByMetadataName(BreakdanceTestContextInstanceCodeFixProvider.TestContextTypeName);
                if (testContext is null)
                {
                    continue;
                }

                var spans = root.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
                    .Where(access => model.GetSymbolInfo(access.Expression, fixAllContext.CancellationToken).Symbol is INamedTypeSymbol type
                        && SymbolEqualityComparer.Default.Equals(type, testContext))
                    .Select(access => access.Expression.Span)
                    .ToList();
                if (spans.Count == 0)
                {
                    continue;
                }

                solution = await BreakdanceTestContextInstanceCodeFixProvider
                    .ReplaceAsync(document, spans, fixAllContext.CancellationToken)
                    .ConfigureAwait(false);
            }

            return CodeAction.Create(
                BreakdanceTestContextInstanceCodeFixProvider.Title,
                _ => Task.FromResult(solution),
                BreakdanceTestContextInstanceCodeFixProvider.Title);
        }

        #endregion

    }

}
