using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Applies the source edits and one project-file removal per project in the scope.
    /// </summary>
    /// <param name="solution">The solution with the attributes removed from C# files.</param>
    /// <param name="projectFiles">The project files that may contain an <c>AssemblyAttribute</c> item.</param>
    internal sealed class BreakdanceTestAssemblyFixAllAction(Solution solution, IReadOnlyCollection<string> projectFiles) : CodeAction
    {

        #region Properties

        /// <inheritdoc />
        public override string EquivalenceKey => BreakdanceTestAssemblyCodeFixProvider.SourceTitle;

        /// <inheritdoc />
        public override string Title => BreakdanceTestAssemblyCodeFixProvider.SourceTitle;

        #endregion

        #region Protected Methods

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

        #endregion

        #region Internal Methods

        /// <summary>
        /// Whether <paramref name="projectFile"/> contains an item for the attribute.
        /// </summary>
        /// <param name="projectFile">The project file path.</param>
        /// <returns><see langword="true"/> when the file has such an item.</returns>
        internal static bool HasItems(string projectFile)
        {
            if (string.IsNullOrWhiteSpace(projectFile))
            {
                return false;
            }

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

        #endregion

    }

}
