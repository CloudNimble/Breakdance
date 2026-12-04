using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.MSTest
{

    /// <summary>
    /// One of two tests that run at the same time, each of which must keep seeing its own context.
    /// </summary>
    [TestClass]
    public class ParallelSecondTests
    {

        #region Public Methods

        [TestMethod]
        public async Task CurrentTestContext_WhileAnotherTestRuns_IsThisTest()
        {
            await ParallelBarrier.ArriveAndWaitAsync();

            CurrentTestContext.TestName.Should().Be(nameof(CurrentTestContext_WhileAnotherTestRuns_IsThisTest));
            CurrentTestContext.FullyQualifiedTestClassName.Should().Be(typeof(ParallelSecondTests).FullName);
        }

        #endregion

    }

}
