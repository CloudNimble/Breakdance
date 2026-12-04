using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NUnit.Framework;

namespace CloudNimble.Breakdance.Tests.NUnit
{

    /// <summary>
    /// Verifies the generated <c>CurrentTestContext</c> and <c>LogAndReturnMessageContentAsync</c> in an NUnit project.
    /// </summary>
    /// <remarks>
    /// NUnit shares one instance of a fixture among the tests it runs in parallel, so each test gets its own instance here,
    /// or <see cref="SetUp"/> would overwrite another test's <see cref="_inSetUp"/>.
    /// </remarks>
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public class CurrentTestContextTests
    {

        #region Fields

        /// <summary>
        /// What <c>CurrentTestContext</c> gave in <see cref="SetUp"/>.
        /// </summary>
        private string _inSetUp;

        #endregion

        #region Public Methods

        /// <summary>
        /// Records <c>CurrentTestContext</c> in test setup.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            _inSetUp = CurrentTestContext.Test.MethodName;
        }

        /// <summary>
        /// Checks <c>CurrentTestContext</c> in test teardown.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            CurrentTestContext.Test.MethodName.Should().Be(_inSetUp, "in TearDown");
        }

        [Test]
        public void CurrentTestContext_InSetUpAndTheTestBody_IsThisTest()
        {
            _inSetUp.Should().Be(nameof(CurrentTestContext_InSetUpAndTheTestBody_IsThisTest), "in SetUp");
            CurrentTestContext.Test.MethodName.Should().Be(nameof(CurrentTestContext_InSetUpAndTheTestBody_IsThisTest));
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

        [TestCase(1)]
        [TestCase(2)]
        public void CurrentTestContext_InATestCase_IsThatCase(int row)
        {
            CurrentTestContext.Test.Arguments.Should().ContainSingle().Which.Should().Be(row);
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
