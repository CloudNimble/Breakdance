using System;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="SolutionlessCodeAction"/>.
    /// </summary>
    [TestClass]
    public class SolutionlessCodeActionTests
    {

        #region Public Methods

        /// <summary>
        /// The action keeps the solution it was given.
        /// </summary>
        [TestMethod]
        public void Constructor_WhenTheSolutionIsPresent_SetsTheTitle()
        {
            using var workspace = new AdhocWorkspace();
            var action = new SolutionlessCodeAction(workspace.CurrentSolution);

            action.Title.Should().Be("Use New");
            action.EquivalenceKey.Should().Be("Use New");
        }

        /// <summary>
        /// A missing solution is rejected.
        /// </summary>
        [TestMethod]
        public void Constructor_WhenTheSolutionIsMissing_Throws()
        {
            FluentActions.Invoking(() => new SolutionlessCodeAction(null)).Should().Throw<ArgumentNullException>();
        }

        #endregion

    }

}
