using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.MSTest
{

    /// <summary>
    /// Records what <c>CurrentTestContext</c> does in assembly setup, where no test is running yet.
    /// </summary>
    [TestClass]
    public static class AssemblySetup
    {

        #region Properties

        /// <summary>
        /// Gets what <c>CurrentTestContext</c> gave in <see cref="AssemblyInitialize"/>: <c>no current test</c> when it threw.
        /// </summary>
        public static string InAssemblyInitialize { get; private set; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Reads <c>CurrentTestContext</c> before any test runs.
        /// </summary>
        /// <param name="context">The assembly's context.</param>
        [AssemblyInitialize]
        public static void AssemblyInitialize(TestContext context)
        {
            try
            {
                _ = CurrentTestContext;
                InAssemblyInitialize = "a current test";
            }
            catch (InvalidOperationException)
            {
                InAssemblyInitialize = "no current test";
            }
        }

        #endregion

    }

}
