using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Makes every synchronous caller of <c>GetTestableHttpServer</c> in the Fix All scope <c>async</c>.
    /// </summary>
    internal sealed class BreakdanceTestableHttpServerSyncFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly BreakdanceTestableHttpServerSyncFixAllProvider Instance = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceTestableHttpServerSyncFixAllProvider"/> class.
        /// </summary>
        private BreakdanceTestableHttpServerSyncFixAllProvider()
        {
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext)
        {
            var documents = fixAllContext.Scope switch
            {
                FixAllScope.Document when fixAllContext.Document is { } document => [document],
                FixAllScope.Project => fixAllContext.Project.Documents,
                FixAllScope.Solution => fixAllContext.Solution.Projects.SelectMany(project => project.Documents),
                _ => [],
            };

            return Task.FromResult<CodeAction?>(CodeAction.Create(
                BreakdanceTestableHttpServerSyncCodeFixProvider.Title,
                cancellationToken => FixAsync(fixAllContext.Solution, documents.Select(document => document.Id).ToList(), cancellationToken),
                nameof(BreakdanceTestableHttpServerSyncCodeFixProvider)));
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Rewrites the synchronous callers in each document.
        /// </summary>
        /// <param name="solution">The solution.</param>
        /// <param name="documentIds">The documents in scope.</param>
        /// <param name="cancellationToken">A token that cancels the rewrite.</param>
        /// <returns>The solution with those callers made <c>async</c>.</returns>
        private static async Task<Solution> FixAsync(Solution solution, IReadOnlyList<DocumentId> documentIds, CancellationToken cancellationToken)
        {
            var changed = solution;
            foreach (var documentId in documentIds)
            {
                var document = changed.GetDocument(documentId);
                if (document is null)
                {
                    continue;
                }

                changed = (await TestableHttpServerRewriter.FixSyncCallersAsync(document, cancellationToken).ConfigureAwait(false)).Project.Solution;
            }

            return changed;
        }

        #endregion

    }

}
