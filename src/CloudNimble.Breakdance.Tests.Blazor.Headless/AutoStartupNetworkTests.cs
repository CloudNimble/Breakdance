using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Blazor.Headless;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// The files an Interactive Auto app requests on a cold visit, and the warm visit that follows them.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public partial class AutoStartupNetworkTests : StartupNetworkTestBase
    {

        #region Properties

        /// <inheritdoc />
        protected override string BaselineName => "StartupNetwork_Auto";

        #endregion

        #region Constructors

        /// <summary>
        /// Arms Interactive Auto against the stock Client assembly.
        /// </summary>
        public AutoStartupNetworkTests()
            : base(InteractiveMode.Auto)
        {
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Stops the host and page session.
        /// </summary>
        [TestCleanup]
        public Task TearDownAsync() => TestTearDownAsync();

        /// <summary>
        /// A cold Auto visit runs on a Server circuit and downloads the baseline's WebAssembly files in the background.
        /// </summary>
        [TestMethod]
        public async Task ColdVisit_RequestsTheBaselineFiles()
        {
            await TestSetupAsync();
            Circuit.ShouldHaveOpened();

            await StartupNetworkShouldMatchBaselineAsync();
        }

        /// <summary>
        /// Once the cold visit has downloaded the WebAssembly files, a reload runs the page on WebAssembly, as a browser does.
        /// </summary>
        /// <remarks>
        /// A reload before Blazor has recorded the download stays on Server, so the test waits with
        /// <see cref="BlazorHeadlessBreakdanceTestBase.WaitForWebAssemblyReadyAsync"/> first.
        /// </remarks>
        [TestMethod]
        public async Task WarmVisit_UsesWebAssembly()
        {
            await TestSetupAsync();
            (await ReadRendererAsync()).Should().Contain("Server");
            var circuits = CircuitProbe.OpenedIds.Count;

            await WaitForWebAssemblyReadyAsync();
            await ReloadAsync();

            CircuitProbe.OpenedIds.Count.Should().Be(circuits, "the warm visit runs on WebAssembly, so it opens no circuit");
            (await ReadRendererAsync()).Should().Contain("WebAssembly");
            await TypeAsync("input[role='combobox']", "ap");
            await ShouldSeeAsync("[data-option='Apple']");
            await ClickAsync("[data-option='Apple']");
            await ShouldSeeAsync("[data-selected]", containing: "Apple");
        }

        /// <summary>
        /// A second setup on the same instance is a new host and a new origin, so its cold visit must wait for its own
        /// download: what the first host's page reported does not carry over.
        /// </summary>
        /// <remarks>
        /// Some test frameworks run every test of a class on one instance. If the first run's download record were kept,
        /// the wait would return at once and the reload would open a second circuit.
        /// </remarks>
        [TestMethod]
        public async Task WarmVisit_AfterASecondSetupOnTheSameInstance_WaitsForItsOwnDownload()
        {
            await TestSetupAsync();
            await WaitForWebAssemblyReadyAsync();
            await TestTearDownAsync();

            await TestSetupAsync();
            (await ReadRendererAsync()).Should().Contain("Server");
            var circuits = CircuitProbe.OpenedIds.Count;

            await WaitForWebAssemblyReadyAsync();
            await ReloadAsync();

            CircuitProbe.OpenedIds.Count.Should().Be(circuits, "the warm visit runs on WebAssembly, so it opens no circuit");
            (await ReadRendererAsync()).Should().Contain("WebAssembly");
        }

        /// <summary>
        /// Writes <c>Baselines/&lt;tfm&gt;/StartupNetwork_Auto.txt</c> when baselines are generated.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        /// <param name="tfm">The target framework being generated.</param>
        [BreakdanceBaseline(PerTfm = true)]
        public Task WriteStartupNetworkBaseline(string projectPath, string tfm) => WriteStartupNetworkBaselineAsync(projectPath, tfm);

        #endregion

        #region Protected Methods

        /// <summary>
        /// Waits until the cold visit has finished the background WebAssembly download.
        /// </summary>
        /// <returns>A task that completes when that download has finished.</returns>
        protected override Task WaitForStartupNetworkAsync() => WaitForWebAssemblyReadyAsync();

        #endregion

    }

}
