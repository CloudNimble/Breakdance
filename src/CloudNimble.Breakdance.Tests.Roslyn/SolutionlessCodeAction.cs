using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Applies a solution edit from <see cref="ComputeOperationsAsync"/> and does not override <c>GetChangedSolutionAsync</c>.
    /// </summary>
    /// <remarks>
    /// Visual Studio's Fix All calls <c>GetChangedSolutionAsync</c>. The base implementation throws
    /// <see cref="System.NotSupportedException"/> naming this action.
    /// </remarks>
    internal sealed class SolutionlessCodeAction : CodeAction
    {

        #region Fields

        private readonly Solution _solution;

        #endregion

        #region Properties

        /// <inheritdoc />
        public override string EquivalenceKey => Title;

        /// <inheritdoc />
        public override string Title => "Use New";

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="SolutionlessCodeAction"/> class.
        /// </summary>
        /// <param name="solution">The solution with the call renamed.</param>
        public SolutionlessCodeAction(Solution solution)
        {
            ArgumentNullException.ThrowIfNull(solution);
            _solution = solution;
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        protected override Task<IEnumerable<CodeActionOperation>> ComputeOperationsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<IEnumerable<CodeActionOperation>>([new ApplyChangesOperation(_solution)]);
        }

        #endregion

    }

}
