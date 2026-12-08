using System.Threading.Tasks;
using FluentAssertions;
using NUnit.Framework;

namespace CloudNimble.Breakdance.Tests.NUnit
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

            CurrentTestContext.Test.MethodName.Should().Be(nameof(CurrentTestContext_WhileAnotherTestRuns_IsThisTest));
            CurrentTestContext.Test.ClassName.Should().Be(typeof(ParallelSecondTests).FullName);
        }

        #endregion

    }

}
