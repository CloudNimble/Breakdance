using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Removes the <c>&lt;AssemblyAttribute&gt;</c> items that add the obsolete <c>[BreakdanceTestAssembly]</c> from a project file
    /// when the code fix is applied.
    /// </summary>
    /// <param name="projectFilePath">The path of the project file.</param>
    /// <remarks>
    /// A project file is not a document in the workspace, so the change cannot be a <see cref="ApplyChangesOperation"/>. The
    /// IDE runs this operation when the developer applies the fix, then reloads the project because its file changed.
    /// <c>dotnet format</c> applies only workspace changes, so on the command line <c>dotnet breakdance upgrade</c> removes the
    /// items instead.
    /// </remarks>
    public sealed class RemoveTestAssemblyItemsOperation(string projectFilePath) : CodeActionOperation
    {

        #region Properties

        /// <summary>
        /// Gets the path of the project file the operation changes.
        /// </summary>
        /// <value>
        /// The path passed to the constructor.
        /// </value>
        public string ProjectFilePath { get; } = projectFilePath;

        /// <inheritdoc />
        public override string Title => BreakdanceTestAssemblyCodeFixProvider.ProjectFileTitle;

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Apply(Workspace workspace, CancellationToken cancellationToken)
        {
            TestAssemblyAttributeItems.TryRemoveFromFile(ProjectFilePath);
        }

        #endregion

    }

}
