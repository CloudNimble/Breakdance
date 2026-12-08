using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace CloudNimble.Breakdance.Tests.XUnit
{

    /// <summary>
    /// Verifies the generated <c>CurrentTestContext</c> and <c>LogAndReturnMessageContentAsync</c> in an xUnit v3 project.
    /// </summary>
    public class CurrentTestContextTests
    {

        #region Fields

        /// <summary>
        /// What <c>CurrentTestContext</c> gave in the constructor, which xUnit runs for every test.
        /// </summary>
        private readonly string _inConstructor;

        #endregion

        #region Constructors

        /// <summary>
        /// Records <c>CurrentTestContext</c> while xUnit constructs the class for a test.
        /// </summary>
        public CurrentTestContextTests()
        {
            _inConstructor = CurrentTestContextReader.TestName;
        }

        #endregion

        #region Public Methods

        [Fact]
        public void CurrentTestContext_InTheConstructorAndTheTestBody_IsThisTest()
        {
            _inConstructor.Should().Be(nameof(CurrentTestContext_InTheConstructorAndTheTestBody_IsThisTest), "in the constructor");
            CurrentTestContext.TestMethod.Should().NotBeNull();
            CurrentTestContext.TestMethod.MethodName.Should().Be(nameof(CurrentTestContext_InTheConstructorAndTheTestBody_IsThisTest));
        }

        [Fact]
        public void CurrentTestContext_FromAHelperClass_IsThisTest()
        {
            CurrentTestContextReader.TestName.Should().Be(nameof(CurrentTestContext_FromAHelperClass_IsThisTest));
        }

        [Fact]
        public async Task CurrentTestContext_AcrossAwaitsTaskRunAndThreads_IsThisTest()
        {
            const string expected = nameof(CurrentTestContext_AcrossAwaitsTaskRunAndThreads_IsThisTest);

            await Task.Delay(10, TestContext.Current.CancellationToken);
            CurrentTestContextReader.TestName.Should().Be(expected, "after an await");

            (await ReadAfterConfigureAwaitFalseAsync()).Should().Be(expected, "after ConfigureAwait(false)");

            (await Task.Run(() => CurrentTestContextReader.TestName, TestContext.Current.CancellationToken)).Should().Be(expected, "inside Task.Run");

            string onThread = null;
            var thread = new Thread(() => onThread = CurrentTestContextReader.TestName);
            thread.Start();
            thread.Join();
            onThread.Should().Be(expected, "on a new thread");
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void CurrentTestContext_InATheory_IsThisTest(int row)
        {
            row.Should().BePositive();
            CurrentTestContextReader.TestName.Should().Be(nameof(CurrentTestContext_InATheory_IsThisTest));
        }

        [Fact]
        public async Task LogAndReturnMessageContentAsync_WithContent_ReturnsTheContent()
        {
            using var response = new HttpResponseMessage { Content = new StringContent("logged") };

            var content = await CurrentTestContext.LogAndReturnMessageContentAsync(response);

            content.Should().Be("logged");
        }

        [Fact]
        public async Task LogAndReturnMessageContentAsync_WithoutContent_ReturnsAnEmptyString()
        {
            using var response = new HttpResponseMessage();

            var content = await CurrentTestContext.LogAndReturnMessageContentAsync(response, nullIsExpected: true);

            content.Should().BeEmpty();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reads the current test's name after an await that does not return to the test's context.
        /// </summary>
        /// <returns>The name of the test method that is running.</returns>
        /// <remarks>
        /// A helper rather than inline in the test, because xUnit1030 forbids <c>ConfigureAwait(false)</c> in test methods.
        /// </remarks>
        private static async Task<string> ReadAfterConfigureAwaitFalseAsync()
        {
            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);
            return CurrentTestContextReader.TestName;
        }

        #endregion

    }

}
