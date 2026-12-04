using System.Threading.Tasks;
using FluentAssertions;

namespace CloudNimble.Breakdance.Tests.TUnit
{

    /// <summary>
    /// One of two tests that run at the same time, each of which must keep seeing its own context.
    /// </summary>
    public class ParallelSecondTests
    {

        #region Public Methods

        [Test]
        public async Task CurrentTestContext_WhileAnotherTestRuns_IsThisTest()
        {
            await ParallelBarrier.ArriveAndWaitAsync();

            CurrentTestContextReader.TestName.Should().Be(nameof(CurrentTestContext_WhileAnotherTestRuns_IsThisTest));
            CurrentTestContext.Metadata.TestDetails.ClassType.Should().Be(typeof(ParallelSecondTests));
        }

        #endregion

    }

}
