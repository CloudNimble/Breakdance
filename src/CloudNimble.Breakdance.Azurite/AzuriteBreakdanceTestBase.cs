using CloudNimble.Breakdance.Assemblies;
using System.Diagnostics;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Azurite
{

    /// <summary>
    /// Defines the core behavior of tests that require an Azurite storage emulator and provides a base for them.
    /// Each derived class must declare its own static <see cref="AzuriteInstance"/> field
    /// and override the <see cref="Azurite"/> property to return it.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class MyTests : AzuriteBreakdanceTestBase
    /// {
    ///     private static AzuriteInstance _azurite;
    ///
    ///     protected override AzuriteInstance Azurite =&gt; _azurite;
    ///
    ///     [ClassInitialize]
    ///     public static async Task ClassInit(TestContext ctx)
    ///     {
    ///         _azurite = await CreateAndStartInstanceAsync(new AzuriteConfiguration
    ///         {
    ///             Services = AzuriteServiceType.All,
    ///             InMemoryPersistence = true,
    ///             Silent = true
    ///         });
    ///     }
    ///
    ///     [ClassCleanup]
    ///     public static async Task ClassCleanup()
    ///     {
    ///         if (_azurite != null)
    ///         {
    ///             await _azurite.DisposeAsync();
    ///             _azurite = null;
    ///         }
    ///     }
    ///
    ///     [TestMethod]
    ///     public void MyTest()
    ///     {
    ///         Assert.IsNotNull(BlobEndpoint);
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// MSTest requires <c>[ClassInitialize]</c> and <c>[ClassCleanup]</c> methods to be static. Static fields on a base class are shared by
    /// every derived class, so to keep test classes from polluting each other, each test class must own its own static instance.
    /// </remarks>
    public abstract class AzuriteBreakdanceTestBase : BreakdanceTestBase
    {

        #region Properties

        /// <summary>
        /// When overridden in a derived class, gets the Azurite instance for the test class.
        /// </summary>
        /// <value>
        /// The derived class's own static <see cref="AzuriteInstance"/>, or <see langword="null"/> before it is created.
        /// </value>
        /// <remarks>
        /// Each derived class must override this to return its own static instance.
        /// </remarks>
        protected abstract AzuriteInstance Azurite { get; }

        /// <summary>
        /// Gets the endpoint URL of the Blob service.
        /// </summary>
        /// <value>
        /// The Blob endpoint, or <see langword="null"/> when <see cref="Azurite"/> is <see langword="null"/>.
        /// </value>
        public string BlobEndpoint => Azurite?.BlobEndpoint;

        /// <summary>
        /// Gets the endpoint URL of the Queue service.
        /// </summary>
        /// <value>
        /// The Queue endpoint, or <see langword="null"/> when <see cref="Azurite"/> is <see langword="null"/>.
        /// </value>
        public string QueueEndpoint => Azurite?.QueueEndpoint;

        /// <summary>
        /// Gets the endpoint URL of the Table service.
        /// </summary>
        /// <value>
        /// The Table endpoint, or <see langword="null"/> when <see cref="Azurite"/> is <see langword="null"/>.
        /// </value>
        public string TableEndpoint => Azurite?.TableEndpoint;

        /// <summary>
        /// Gets the port of the Blob service.
        /// </summary>
        /// <value>
        /// The port number, or <see langword="null"/> if the service has not started.
        /// </value>
        public int? BlobPort => Azurite?.BlobPort;

        /// <summary>
        /// Gets the port of the Queue service.
        /// </summary>
        /// <value>
        /// The port number, or <see langword="null"/> if the service has not started.
        /// </value>
        public int? QueuePort => Azurite?.QueuePort;

        /// <summary>
        /// Gets the port of the Table service.
        /// </summary>
        /// <value>
        /// The port number, or <see langword="null"/> if the service has not started.
        /// </value>
        public int? TablePort => Azurite?.TablePort;

        /// <summary>
        /// Gets a connection string for the Azurite development storage account.
        /// </summary>
        /// <value>
        /// The connection string, or <see langword="null"/> when <see cref="Azurite"/> is <see langword="null"/>.
        /// </value>
        public string ConnectionString => Azurite?.GetConnectionString();

        #endregion

        #region Static Factory Methods

        /// <summary>
        /// Asynchronously creates and starts an Azurite instance with the specified configuration.
        /// </summary>
        /// <param name="config">The configuration for the instance, or <see langword="null"/> to use the defaults.</param>
        /// <returns>
        /// A task object that, when awaited, produces the running <see cref="AzuriteInstance"/>.
        /// </returns>
        /// <remarks>
        /// Call this from your <c>[ClassInitialize]</c> or <c>[AssemblyInitialize]</c> method. When <see cref="AzuriteConfiguration.InstanceName"/>
        /// is not set, it is set to the name of the calling class.
        /// </remarks>
        protected static async Task<AzuriteInstance> CreateAndStartInstanceAsync(AzuriteConfiguration config = null)
        {
            config ??= new AzuriteConfiguration();

            // Auto-populate instance name from caller's class name if not set
            if (string.IsNullOrWhiteSpace(config.InstanceName))
            {
                var callerType = new StackFrame(1).GetMethod()?.DeclaringType;
                config.InstanceName = callerType?.Name ?? "Unknown";
            }

            var instance = new AzuriteInstance(config);
            await instance.StartAsync();
            return instance;
        }

        /// <summary>
        /// Asynchronously stops and disposes an Azurite instance.
        /// </summary>
        /// <param name="instance">The instance to stop and dispose, or <see langword="null"/> to do nothing.</param>
        /// <returns>
        /// A task that represents the asynchronous stop.
        /// </returns>
        /// <remarks>
        /// Call this from your <c>[ClassCleanup]</c> or <c>[AssemblyCleanup]</c> method.
        /// </remarks>
        protected static async Task StopAndDisposeAsync(AzuriteInstance instance)
        {
            if (instance is not null)
            {
                await instance.DisposeAsync();
            }
        }

        #endregion

    }

}
