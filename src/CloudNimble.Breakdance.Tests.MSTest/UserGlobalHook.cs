using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.MSTest
{

    /// <summary>
    /// A user's own <c>[GlobalTestInitialize]</c>, which must keep running next to the one Breakdance generates.
    /// </summary>
    [TestClass]
    public static class UserGlobalHook
    {

        #region Fields

        /// <summary>
        /// How many times MSTest has called <see cref="Initialize"/>.
        /// </summary>
        public static int Calls;

        #endregion

        #region Public Methods

        /// <summary>
        /// Counts the call.
        /// </summary>
        /// <param name="context">The test's context.</param>
        [GlobalTestInitialize]
        public static void Initialize(TestContext context)
        {
            Interlocked.Increment(ref Calls);
        }

        #endregion

    }

}
