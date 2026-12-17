using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Blazor.Headless;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// The files an Interactive Server app requests while it starts.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public partial class ServerStartupNetworkTests : StartupNetworkTestBase
    {

        #region Properties

        /// <inheritdoc />
        protected override string BaselineName => "StartupNetwork_Server";

        #endregion

        #region Constructors

        /// <summary>
        /// Arms Interactive Server against the Client assembly.
        /// </summary>
        public ServerStartupNetworkTests()
            : base(InteractiveMode.Server)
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
        /// A Server start requests the baseline's files and nothing else: no WebAssembly runtime.
        /// </summary>
        [TestMethod]
        public async Task Startup_RequestsTheBaselineFiles()
        {
            await TestSetupAsync();

            await StartupNetworkShouldMatchBaselineAsync();
        }

        /// <summary>
        /// Writes <c>Baselines/&lt;tfm&gt;/StartupNetwork_Server.txt</c> when baselines are generated.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        /// <param name="tfm">The target framework being generated.</param>
        [BreakdanceBaseline(PerTfm = true)]
        public Task WriteStartupNetworkBaseline(string projectPath, string tfm) => WriteStartupNetworkBaselineAsync(projectPath, tfm);

        #endregion

    }

}
