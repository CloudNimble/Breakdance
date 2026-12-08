using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.MSTest
{

    /// <summary>
    /// Verifies the generated <c>CurrentTestContext</c> and <c>LogAndReturnMessageContentAsync</c> in an MSTest project.
    /// </summary>
    [TestClass]
    public class CurrentTestContextTests
    {

        #region Public Methods

        [TestMethod]
        public void CurrentTestContext_InTheTestBody_IsThisTest()
        {
            CurrentTestContext.TestName.Should().Be(nameof(CurrentTestContext_InTheTestBody_IsThisTest));
        }

        [TestMethod]
        public void CurrentTestContext_FromAHelperClass_IsThisTest()
        {
            CurrentTestContextReader.TestName.Should().Be(nameof(CurrentTestContext_FromAHelperClass_IsThisTest));
        }

        [TestMethod]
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

        [TestMethod]
        public async Task LogAndReturnMessageContentAsync_WithContent_ReturnsTheContent()
        {
            using var response = new HttpResponseMessage { Content = new StringContent("logged") };

            var content = await CurrentTestContext.LogAndReturnMessageContentAsync(response);

            content.Should().Be("logged");
        }

        [TestMethod]
        public async Task LogAndReturnMessageContentAsync_WithoutContent_ReturnsAnEmptyString()
        {
            using var response = new HttpResponseMessage();

            var content = await CurrentTestContext.LogAndReturnMessageContentAsync(response, nullIsExpected: true);

            content.Should().BeEmpty();
        }

        #endregion

    }

}
