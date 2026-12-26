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
    /// Removes every <c>[BreakdanceTestAssembly]</c> in the Fix All scope. The compiler reports the id, so this provider
    /// finds the attributes itself.
    /// </summary>
    internal sealed class BreakdanceTestAssemblyFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly BreakdanceTestAssemblyFixAllProvider Instance = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceTestAssemblyFixAllProvider"/> class.
        /// </summary>
        private BreakdanceTestAssemblyFixAllProvider()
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
            var projectFiles = new HashSet<string>();
            foreach (var documentId in documents.Select(document => document.Id).ToList())
            {
                var document = solution.GetDocument(documentId);
                if (document is null)
                {
                    continue;
                }

                if (document.Project.FilePath is { } projectFile)
                {
                    projectFiles.Add(projectFile);
                }

                solution = await BreakdanceTestAssemblyCodeFixProvider.RemoveAllAsync(document, fixAllContext.CancellationToken)
                    .ConfigureAwait(false);
            }

            return new BreakdanceTestAssemblyFixAllAction(solution, projectFiles);
        }

        #endregion

    }

}
