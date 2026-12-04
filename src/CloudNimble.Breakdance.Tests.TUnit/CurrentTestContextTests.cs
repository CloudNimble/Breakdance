using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;

namespace CloudNimble.Breakdance.Tests.TUnit
{

    /// <summary>
    /// Verifies the generated <c>CurrentTestContext</c> and <c>LogAndReturnMessageContentAsync</c> in a TUnit project.
    /// </summary>
    public class CurrentTestContextTests
    {

        #region Fields

        /// <summary>
        /// What <c>CurrentTestContext</c> gave in <see cref="BeforeTest"/>.
        /// </summary>
        private string _inBeforeTest;

        #endregion

        #region Public Methods

        /// <summary>
        /// Checks <c>CurrentTestContext</c> in the hook TUnit runs after each test.
        /// </summary>
        [After(Test)]
        public void AfterTest()
        {
            CurrentTestContextReader.TestName.Should().Be(_inBeforeTest, "in the After(Test) hook");
        }

        /// <summary>
        /// Records <c>CurrentTestContext</c> in the hook TUnit runs before each test.
        /// </summary>
        [Before(Test)]
        public void BeforeTest()
        {
            _inBeforeTest = CurrentTestContextReader.TestName;
        }

        [Test]
        public void CurrentTestContext_InTheBeforeHookAndTheTestBody_IsThisTest()
        {
            _inBeforeTest.Should().Be(nameof(CurrentTestContext_InTheBeforeHookAndTheTestBody_IsThisTest), "in the Before(Test) hook");
            CurrentTestContext.Metadata.TestDetails.MethodName.Should().Be(nameof(CurrentTestContext_InTheBeforeHookAndTheTestBody_IsThisTest));
        }

        [Test]
        public void CurrentTestContext_FromAHelperClass_IsThisTest()
        {
            CurrentTestContextReader.TestName.Should().Be(nameof(CurrentTestContext_FromAHelperClass_IsThisTest));
        }

        [Test]
        public async Task CurrentTestContext_AcrossAwaitsTaskRunAndThreads_IsThisTest()
        {
            const string expected = nameof(CurrentTestContext_AcrossAwaitsTaskRunAndThreads_IsThisTest);

            await Task.Delay(10);
            CurrentTestContextReader.TestName.Should().Be(expected, "after an await");

            await Task.Delay(10).ConfigureAwait(false);
            CurrentTestContextReader.TestName.Should().Be(expected, "after ConfigureAwait(false)");

            (await Task.Run(() => CurrentTestContextReader.TestName)).Should().Be(expected, "inside Task.Run");

            string onThread = null;
            var thread = new Thread(() => onThread = CurrentTestContextReader.TestName);
            thread.Start();
            thread.Join();
            onThread.Should().Be(expected, "on a new thread");
        }

        [Test]
        [Arguments(1)]
        [Arguments(2)]
        public void CurrentTestContext_WithArguments_IsThatCase(int row)
        {
            CurrentTestContext.Metadata.TestDetails.TestMethodArguments.Should().ContainSingle().Which.Should().Be(row);
        }

        [Test]
        public async Task LogAndReturnMessageContentAsync_WithContent_ReturnsTheContent()
        {
            using var response = new HttpResponseMessage { Content = new StringContent("logged") };

            var content = await CurrentTestContext.LogAndReturnMessageContentAsync(response);

            content.Should().Be("logged");
        }

        [Test]
        public async Task LogAndReturnMessageContentAsync_WithoutContent_ReturnsAnEmptyString()
        {
            using var response = new HttpResponseMessage();

            var content = await CurrentTestContext.LogAndReturnMessageContentAsync(response, nullIsExpected: true);

            content.Should().BeEmpty();
        }

        #endregion

    }

}
