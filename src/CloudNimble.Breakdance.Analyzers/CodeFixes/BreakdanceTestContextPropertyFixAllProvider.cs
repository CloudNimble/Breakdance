using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Removes every redeclared <c>TestContext</c> property in the Fix All scope, with the reads of each.
    /// </summary>
    internal sealed class BreakdanceTestContextPropertyFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly BreakdanceTestContextPropertyFixAllProvider Instance = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceTestContextPropertyFixAllProvider"/> class.
        /// </summary>
        private BreakdanceTestContextPropertyFixAllProvider()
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
                if (document is null)
                {
                    continue;
                }

                var diagnostics = await fixAllContext.GetDocumentDiagnosticsAsync(document).ConfigureAwait(false);
                var spans = diagnostics
                    .Where(diagnostic => diagnostic.Id == BreakdanceDiagnostics.TestContextProperty.Id)
                    .Select(diagnostic => diagnostic.Location.SourceSpan)
                    .ToList();
                if (spans.Count == 0)
                {
                    continue;
                }

                solution = await BreakdanceTestContextPropertyCodeFixProvider
                    .FixAsync(document.Project, spans, document.Id, fixAllContext.CancellationToken)
                    .ConfigureAwait(false);
            }

            return CodeAction.Create(
                BreakdanceTestContextPropertyCodeFixProvider.Title,
                _ => Task.FromResult(solution),
                BreakdanceTestContextPropertyCodeFixProvider.Title);
        }

        #endregion

    }

}
