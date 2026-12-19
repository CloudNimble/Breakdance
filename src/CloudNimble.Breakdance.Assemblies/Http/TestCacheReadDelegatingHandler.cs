using System;

namespace CloudNimble.Breakdance.Assemblies.Http
{

    /// <summary>
    /// Represents a handler that answers requests with responses read from files instead of the network.
    /// </summary>
    /// <remarks>
    /// This API is obsolete. Use <see cref="ResponseSnapshotReplayHandler"/> instead. This class will be removed in a future
    /// major version.
    /// </remarks>
    [Obsolete("Use ResponseSnapshotReplayHandler instead. This class will be removed in a future major version.", DiagnosticId = "BREAK7003")]
    public class TestCacheReadDelegatingHandler : ResponseSnapshotReplayHandler
    {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="TestCacheReadDelegatingHandler"/> class that reads response files from
        /// the specified folder.
        /// </summary>
        /// <param name="responseFilesPath">The root folder that contains response files, absolute or relative to the current directory.</param>
        /// <remarks>
        /// This API is obsolete. Use the <see cref="ResponseSnapshotReplayHandler"/> constructor instead.
        /// </remarks>
        public TestCacheReadDelegatingHandler(string responseFilesPath) : base(responseFilesPath)
        {
        }

        #endregion

    }

}
