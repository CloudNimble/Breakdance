using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.MSTest
{

    /// <summary>
    /// Verifies <c>CurrentTestContext</c> in every stage of MSTest's test lifecycle, which the generated
    /// <c>[GlobalTestInitialize]</c> hook has to cover.
    /// </summary>
    /// <remarks>
    /// <c>[Retry]</c> is verified by <c>CurrentTestContext_InMSTest_FollowsEveryStageOfTheTestLifecycle</c> in
    /// <c>Tests.Analyzers</c> instead: forcing a retry needs a failing first attempt, which MSTest 4.5 reports as a failed result.
    /// </remarks>
    [TestClass]
    public class LifecycleTests
    {

        #region Fields

        /// <summary>
        /// What <c>CurrentTestContext</c> gave in <see cref="ClassInitialize"/>.
        /// </summary>
        private static string _inClassInitialize;

        /// <summary>
        /// What <c>CurrentTestContext</c> gave in the constructor.
        /// </summary>
        private readonly string _inConstructor;

        /// <summary>
        /// What <c>CurrentTestContext</c> gave in <see cref="TestInitialize"/>.
        /// </summary>
        private string _inTestInitialize;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the context MSTest populates, to compare <c>CurrentTestContext</c> with.
        /// </summary>
        public TestContext TestContext { get; set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Records <c>CurrentTestContext</c> while MSTest constructs the class for a test.
        /// </summary>
        public LifecycleTests()
        {
            _inConstructor = CurrentTestContext.TestName;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Records <c>CurrentTestContext</c> in class setup, where no test is running.
        /// </summary>
        /// <param name="context">The class's context.</param>
        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            try
            {
                _ = CurrentTestContext;
                _inClassInitialize = "a current test";
            }
            catch (InvalidOperationException)
            {
                _inClassInitialize = "no current test";
            }
        }

        /// <summary>
        /// Checks <c>CurrentTestContext</c> in test cleanup.
        /// </summary>
        [TestCleanup]
        public void TestCleanup()
        {
            CurrentTestContext.TestName.Should().Be(TestContext.TestName, "in TestCleanup");
        }

        /// <summary>
        /// Records <c>CurrentTestContext</c> in test setup.
        /// </summary>
        [TestInitialize]
        public void TestInitialize()
        {
            _inTestInitialize = CurrentTestContext.TestName;
        }

        [TestMethod]
        public void CurrentTestContext_InEveryStage_IsThisTest_AndThrowsInClassSetup()
        {
            const string expected = nameof(CurrentTestContext_InEveryStage_IsThisTest_AndThrowsInClassSetup);

            _inConstructor.Should().Be(expected, "in the constructor");
            _inTestInitialize.Should().Be(expected, "in TestInitialize");
            _inClassInitialize.Should().Be("no current test", "no test runs during ClassInitialize");
        }

        [TestMethod]
        public void CurrentTestContext_InAssemblyInitialize_Throws()
        {
            AssemblySetup.InAssemblyInitialize.Should().Be("no current test", "no test runs during AssemblyInitialize");
        }

        [STATestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public void CurrentTestContext_OnAnStaThread_IsThisTest()
        {
            // STA threads exist only on Windows; MSTest runs this test on one it creates.
            Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.STA);
            CurrentTestContext.TestName.Should().Be(nameof(CurrentTestContext_OnAnStaThread_IsThisTest));
        }

        [TestMethod]
        public void CurrentTestContext_IsTheSameInstanceAsTheProperty_AndTheUsersOwnHookStillRuns()
        {
            CurrentTestContext.Should().BeSameAs(TestContext);
            UserGlobalHook.Calls.Should().BePositive();
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        public void CurrentTestContext_InADataRow_IsThatRow(int row)
        {
            CurrentTestContext.TestData.Should().ContainSingle().Which.Should().Be(row);
        }

        [TestMethod]
        [Timeout(5000, CooperativeCancellation = true)]
        public async Task CurrentTestContext_UnderATimeout_IsThisTest()
        {
            await Task.Delay(10);
            CurrentTestContext.TestName.Should().Be(nameof(CurrentTestContext_UnderATimeout_IsThisTest));
        }

        #endregion

    }

}
