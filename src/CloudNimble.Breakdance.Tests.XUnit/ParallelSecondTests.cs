using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace CloudNimble.Breakdance.Tests.XUnit
{

    /// <summary>
    /// One of two tests that run at the same time, each of which must keep seeing its own context.
    /// </summary>
    /// <remarks>
    /// xUnit runs test classes in parallel but the tests of one class one at a time, so the two tests are in two classes.
    /// </remarks>
    public class ParallelSecondTests
    {

        #region Public Methods

        [Fact]
        public async Task CurrentTestContext_WhileAnotherTestRuns_IsThisTest()
        {
            await ParallelBarrier.ArriveAndWaitAsync();

            CurrentTestContextReader.TestName.Should().Be(nameof(CurrentTestContext_WhileAnotherTestRuns_IsThisTest));
            CurrentTestContext.TestClass.Should().NotBeNull();
            CurrentTestContext.TestClass.TestClassName.Should().Be(typeof(ParallelSecondTests).FullName);
        }

        #endregion

    }

}
