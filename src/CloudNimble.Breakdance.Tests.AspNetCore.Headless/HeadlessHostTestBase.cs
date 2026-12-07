using CloudNimble.Breakdance.AspNetCore.Headless;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Shared Kestrel + Starling host for live <see cref="AspNetCoreHeadlessBreakdanceTestBase"/> tests.
    /// </summary>
    public abstract class HeadlessHostTestBase : AspNetCoreHeadlessBreakdanceTestBase
    {

        #region Constructors

        /// <summary>
        /// Maps the static HTML test pages.
        /// </summary>
        protected HeadlessHostTestBase()
        {
            ConfigureApp = HeadlessTestPages.Map;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Starts Kestrel and the page session.
        /// </summary>
        [TestInitialize]
        public Task SetupAsync() => TestSetupAsync();

        /// <summary>
        /// Stops the host and page session.
        /// </summary>
        [TestCleanup]
        public Task TearDownAsync() => TestTearDownAsync();

        #endregion

        #region Private Methods

        /// <summary>
        /// Walks a tester-facing accessibility tree.
        /// </summary>
        /// <param name="node">Root node.</param>
        /// <returns>Every node.</returns>
        protected static IEnumerable<HeadlessAccessibilityNode> Flatten(HeadlessAccessibilityNode node)
        {
            yield return node;
            foreach (var child in node.Children)
            {
                foreach (var descendant in Flatten(child))
                {
                    yield return descendant;
                }
            }
        }

        #endregion

    }

}
