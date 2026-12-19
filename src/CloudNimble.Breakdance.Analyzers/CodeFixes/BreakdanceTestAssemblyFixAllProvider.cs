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

        #region Nested Types

        /// <summary>
        /// Applies the source edits and one project-file removal per project in the scope.
        /// </summary>
        /// <param name="solution">The solution with the attributes removed from C# files.</param>
        /// <param name="projectFiles">The project files that may contain an <c>AssemblyAttribute</c> item.</param>
        private sealed class BreakdanceTestAssemblyFixAllAction(Solution solution, IReadOnlyCollection<string> projectFiles) : CodeAction
        {

            /// <inheritdoc />
            public override string Title => BreakdanceTestAssemblyCodeFixProvider.SourceTitle;

            /// <inheritdoc />
            public override string EquivalenceKey => BreakdanceTestAssemblyCodeFixProvider.SourceTitle;

            /// <inheritdoc />
            protected override async Task<IEnumerable<CodeActionOperation>> ComputeOperationsAsync(CancellationToken cancellationToken)
            {
                var operations = new List<CodeActionOperation> { new ApplyChangesOperation(solution) };
                foreach (var projectFile in projectFiles)
                {
                    if (await Task.Run(() => HasItems(projectFile), cancellationToken).ConfigureAwait(false))
                    {
                        operations.Add(new RemoveTestAssemblyItemsOperation(projectFile));
                    }
                }

                return operations;
            }

            /// <summary>
            /// Returns the solution with the attributes removed from C# files.
            /// </summary>
            /// <param name="cancellationToken">The cancellation token.</param>
            /// <returns>The solution passed to this action.</returns>
            /// <remarks>
            /// Visual Studio's Fix All calls this method. The base implementation calls GetChangedDocumentAsync, which throws
            /// <see cref="System.NotSupportedException"/> naming this action. The project-file removals stay on
            /// <see cref="ComputeOperationsAsync(CancellationToken)"/>.
            /// </remarks>
            protected override Task<Solution?> GetChangedSolutionAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult<Solution?>(solution);
            }

            /// <summary>
            /// Whether <paramref name="projectFile"/> contains an item for the attribute.
            /// </summary>
            /// <param name="projectFile">The project file path.</param>
            /// <returns><see langword="true"/> when the file has such an item.</returns>
            private static bool HasItems(string projectFile)
            {
#pragma warning disable RS1035
                try
                {
                    return System.IO.File.Exists(projectFile)
                        && TestAssemblyAttributeItems.TryRemove(System.IO.File.ReadAllText(projectFile), out _);
                }
                catch (System.Exception exception) when (exception is System.IO.IOException or System.Xml.XmlException or System.UnauthorizedAccessException)
                {
                    return false;
                }
#pragma warning restore RS1035
            }

        }

        #endregion

    }

}
