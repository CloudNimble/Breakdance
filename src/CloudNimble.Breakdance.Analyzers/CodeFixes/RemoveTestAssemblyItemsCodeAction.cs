using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CodeActions;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// The code action that removes <c>[BreakdanceTestAssembly]</c> from a project file through a
    /// <see cref="RemoveTestAssemblyItemsOperation"/>.
    /// </summary>
    /// <param name="projectFilePath">The path of the project file.</param>
    /// <remarks>
    /// <see cref="CodeAction.Create(string, System.Func{CancellationToken, Task{Microsoft.CodeAnalysis.Solution}}, string)"/>
    /// only makes actions that change the workspace, so an action that edits a file outside it overrides
    /// <see cref="ComputeOperationsAsync(CancellationToken)"/>. It shows no preview, because the IDE previews only workspace changes.
    /// </remarks>
    public sealed class RemoveTestAssemblyItemsCodeAction(string projectFilePath) : CodeAction
    {

        #region Properties

        /// <inheritdoc />
        public override string EquivalenceKey => nameof(RemoveTestAssemblyItemsCodeAction);

        /// <inheritdoc />
        public override string Title => BreakdanceTestAssemblyCodeFixProvider.ProjectFileTitle;

        #endregion

        #region Protected Methods

        /// <inheritdoc />
        protected override Task<IEnumerable<CodeActionOperation>> ComputeOperationsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<CodeActionOperation>>([new RemoveTestAssemblyItemsOperation(projectFilePath)]);

        /// <inheritdoc />
        protected override Task<IEnumerable<CodeActionOperation>> ComputePreviewOperationsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<CodeActionOperation>>([]);

        #endregion

    }

}
