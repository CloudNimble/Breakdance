namespace CloudNimble.Breakdance.Azurite
{

    /// <summary>
    /// Represents the configuration options for an Azurite instance.
    /// </summary>
    public class AzuriteConfiguration
    {

        #region Properties

        /// <summary>
        /// Gets or sets the services to start.
        /// </summary>
        /// <value>
        /// A bitwise combination of the enumeration values that specifies the services. The default is <see cref="AzuriteServiceType.All"/>.
        /// </value>
        public AzuriteServiceType Services { get; set; } = AzuriteServiceType.All;

        /// <summary>
        /// Gets or sets a value that indicates whether storage is kept in memory instead of on disk.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to use in-memory persistence with no disk storage; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool InMemoryPersistence { get; set; } = true;

        /// <summary>
        /// Gets or sets a value that indicates whether Azurite runs in silent mode, without access logs.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to run silently; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool Silent { get; set; } = true;

        /// <summary>
        /// Gets or sets the memory limit for in-memory storage.
        /// </summary>
        /// <value>
        /// The limit, in megabytes, or <see langword="null"/> for no limit. It applies only when <see cref="InMemoryPersistence"/> is <see langword="true"/>.
        /// </value>
        public int? ExtentMemoryLimitMB { get; set; }

        /// <summary>
        /// Gets or sets a value that indicates whether Azurite skips API version checking.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to skip the check; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool SkipApiVersionCheck { get; set; } = true;

        /// <summary>
        /// Gets or sets a value that indicates whether Azurite telemetry is disabled.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to disable telemetry; otherwise, <see langword="false"/>. The default is <see langword="true"/>.
        /// </value>
        public bool DisableTelemetry { get; set; } = true;

        /// <summary>
        /// Gets or sets a value that indicates whether Azurite runs in loose mode, ignoring unsupported headers and parameters.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to enable loose mode; otherwise, <see langword="false"/>. The default is <see langword="false"/>.
        /// </value>
        public bool LooseMode { get; set; } = false;

        /// <summary>
        /// Gets or sets the port of the Blob service.
        /// </summary>
        /// <value>
        /// The port number, or <see langword="null"/> to let Azurite choose its default and read the actual port from its output.
        /// </value>
        public int? BlobPort { get; set; }

        /// <summary>
        /// Gets or sets the port of the Queue service.
        /// </summary>
        /// <value>
        /// The port number, or <see langword="null"/> to let Azurite choose its default and read the actual port from its output.
        /// </value>
        public int? QueuePort { get; set; }

        /// <summary>
        /// Gets or sets the port of the Table service.
        /// </summary>
        /// <value>
        /// The port number, or <see langword="null"/> to let Azurite choose its default and read the actual port from its output.
        /// </value>
        public int? TablePort { get; set; }

        /// <summary>
        /// Gets or sets the workspace folder for disk persistence.
        /// </summary>
        /// <value>
        /// The workspace path. It is used only when <see cref="InMemoryPersistence"/> is <see langword="false"/>.
        /// </value>
        public string Location { get; set; }

        /// <summary>
        /// Gets or sets the path of the debug log file.
        /// </summary>
        /// <value>
        /// The log file path, or <see langword="null"/> for no debug logging.
        /// </value>
        public string DebugLogPath { get; set; }

        /// <summary>
        /// Gets or sets how long to wait for Azurite to start.
        /// </summary>
        /// <value>
        /// The timeout, in seconds. The default is 30.
        /// </value>
        public int StartupTimeoutSeconds { get; set; } = 30;

        /// <summary>
        /// Gets or sets a value that indicates whether random ports are assigned to services whose ports are not specified.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to assign random ports in the 20000-30000 range when ports are <see langword="null"/>; otherwise, <see langword="false"/>.
        /// The default is <see langword="true"/>.
        /// </value>
        public bool AutoAssignPorts { get; set; } = true;

        /// <summary>
        /// Gets or sets the maximum number of retries when ports conflict.
        /// </summary>
        /// <value>
        /// The maximum number of retries. The default is 20. It applies only when <see cref="AutoAssignPorts"/> is <see langword="true"/>.
        /// </value>
        public int MaxRetries { get; set; } = 20;

        /// <summary>
        /// Gets or sets a name that identifies the Azurite instance, such as the test class name.
        /// </summary>
        /// <value>
        /// The instance name, or <see langword="null"/> to use <c>Unknown</c>.
        /// </value>
        /// <remarks>
        /// The name is used for process identification and debugging. The Node.js process is started with the title
        /// <c>Breakdance.Azurite - {InstanceName}</c>, which appears in its command line.
        /// </remarks>
        public string InstanceName { get; set; }

        #endregion

    }

}
