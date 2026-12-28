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
    /// Renames every obsolete response-cache handler in a document, project, or solution.
    /// </summary>
    /// <remarks>
    /// The compiler reports BREAK7003, so this provider finds the types itself. Visual Studio's Fix All would otherwise
    /// ask only analyzers that declare the id and change nothing.
    /// </remarks>
    internal sealed class BreakdanceResponseSnapshotFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly BreakdanceResponseSnapshotFixAllProvider Instance = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceResponseSnapshotFixAllProvider"/> class.
        /// </summary>
        private BreakdanceResponseSnapshotFixAllProvider()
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
            var documentIds = documents.Select(document => document.Id).ToList();

            return Task.FromResult<CodeAction?>(CodeAction.Create(
                BreakdanceResponseSnapshotCodeFixProvider.Title,
                cancellationToken => FixAsync(fixAllContext.Solution, documentIds, cancellationToken),
                nameof(BreakdanceResponseSnapshotCodeFixProvider)));
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Renames the obsolete handlers in each document.
        /// </summary>
        /// <param name="solution">The solution.</param>
        /// <param name="documentIds">The documents in scope.</param>
        /// <param name="cancellationToken">A token that cancels the rename.</param>
        /// <returns>The solution with the handlers renamed.</returns>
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

                changed = (await BreakdanceResponseSnapshotCodeFixProvider.FixDocumentAsync(document, cancellationToken).ConfigureAwait(false)).Project.Solution;
            }

            return changed;
        }

        #endregion

    }

}
