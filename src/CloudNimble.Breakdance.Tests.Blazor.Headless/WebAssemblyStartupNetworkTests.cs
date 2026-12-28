using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Blazor.Headless;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// The files an Interactive WebAssembly app requests while it starts.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public partial class WebAssemblyStartupNetworkTests : StartupNetworkTestBase
    {

        #region Properties

        /// <inheritdoc />
        protected override string BaselineName => "StartupNetwork_WebAssembly";

        #endregion

        #region Constructors

        /// <summary>
        /// Arms Interactive WebAssembly against the stock Client assembly.
        /// </summary>
        public WebAssemblyStartupNetworkTests()
            : base(InteractiveMode.WebAssembly)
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
        /// A WebAssembly start requests the runtime, every assembly and the globalization data, each with status 200.
        /// </summary>
        [TestMethod]
        public async Task Startup_RequestsTheBaselineFiles()
        {
            await TestSetupAsync();

            await StartupNetworkShouldMatchBaselineAsync();
        }

        /// <summary>
        /// Writes <c>Baselines/&lt;tfm&gt;/StartupNetwork_WebAssembly.txt</c> when baselines are generated.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        /// <param name="tfm">The target framework being generated.</param>
        [BreakdanceBaseline(PerTfm = true)]
        public Task WriteStartupNetworkBaseline(string projectPath, string tfm) => WriteStartupNetworkBaselineAsync(projectPath, tfm);

        #endregion

    }

}
