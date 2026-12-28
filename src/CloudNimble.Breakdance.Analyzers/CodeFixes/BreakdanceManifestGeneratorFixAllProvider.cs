using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Replaces every <c>[BreakdanceManifestGenerator]</c> in a document, project or solution with <c>[BreakdanceBaseline]</c>.
    /// </summary>
    /// <remarks>
    /// It finds the attributes itself instead of asking the host for BREAK7000 diagnostics. The compiler reports that id from
    /// the attribute's <c>[Obsolete(DiagnosticId = ...)]</c>, and Visual Studio's Fix All only asks analyzers that declare the
    /// id, so the host has no diagnostics to give and the batch fixer changes nothing.
    /// </remarks>
    internal sealed class BreakdanceManifestGeneratorFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly BreakdanceManifestGeneratorFixAllProvider Instance = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceManifestGeneratorFixAllProvider"/> class.
        /// </summary>
        private BreakdanceManifestGeneratorFixAllProvider()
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
            var solution = fixAllContext.Solution;

            return Task.FromResult<CodeAction?>(CodeAction.Create(
                BreakdanceManifestGeneratorCodeFixProvider.Title,
                cancellationToken => ReplaceAllAsync(solution, documentIds, cancellationToken),
                nameof(BreakdanceManifestGeneratorFixAllProvider)));
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Replaces every use of the attribute in a set of documents.
        /// </summary>
        /// <param name="solution">The solution that contains the documents.</param>
        /// <param name="documentIds">The documents to fix.</param>
        /// <param name="cancellationToken">A token that cancels the replacement.</param>
        /// <returns>
        /// The solution with the attributes replaced.
        /// </returns>
        internal static async Task<Solution> ReplaceAllAsync(Solution solution, IReadOnlyList<DocumentId> documentIds, CancellationToken cancellationToken)
        {
            var changed = solution;

            foreach (var documentId in documentIds)
            {
                // The semantic model comes from the original solution: a document's names do not depend on another's edits.
                var document = solution.GetDocument(documentId);
                if (document is null || !document.SupportsSemanticModel
                    || await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } root)
                {
                    continue;
                }

                var attributes = root.DescendantNodes().OfType<AttributeSyntax>().ToList();
                if (attributes.Count == 0)
                {
                    continue;
                }

                var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
                var obsolete = semanticModel?.Compilation.GetTypeByMetadataName(BreakdanceBaselineGenerator.ManifestGeneratorAttributeName);
                if (semanticModel is null || obsolete is null)
                {
                    continue;
                }

                var names = attributes
                    .Where(attribute => SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(attribute, cancellationToken).Symbol?.ContainingType, obsolete))
                    .Select(attribute => attribute.Name)
                    .ToList();
                if (names.Count > 0)
                {
                    changed = changed.WithDocumentSyntaxRoot(
                        documentId,
                        root.ReplaceNodes(names, (name, _) => BreakdanceManifestGeneratorCodeFixProvider.CreateReplacement(name)));
                }
            }

            return changed;
        }

        #endregion

    }

}
