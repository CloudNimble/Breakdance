using System;
using System.Net.Http;

namespace CloudNimble.Breakdance.Assemblies.Http
{

    /// <summary>
    /// Provides the base for <see cref="DelegatingHandler"/> implementations that capture HTTP responses to files and replay
    /// them in tests.
    /// </summary>
    /// <remarks>
    /// This API is obsolete. Use <see cref="ResponseSnapshotHandlerBase"/> instead. This class will be removed in a future
    /// major version.
    /// </remarks>
    [Obsolete("Use ResponseSnapshotHandlerBase instead. This class will be removed in a future major version.", DiagnosticId = "BREAK7003")]
    public class TestCacheDelegatingHandlerBase : ResponseSnapshotHandlerBase
    {

        #region Properties

        /// <summary>
        /// Gets the root folder where response files are read and written.
        /// </summary>
        /// <value>
        /// The same value as <see cref="ResponseSnapshotHandlerBase.ResponseSnapshotsPath"/>.
        /// </value>
        /// <remarks>
        /// This API is obsolete. Use <see cref="ResponseSnapshotHandlerBase.ResponseSnapshotsPath"/> instead. This property will
        /// be removed in a future major version.
        /// </remarks>
        [Obsolete("Use ResponseSnapshotsPath instead. This property will be removed in a future major version.", DiagnosticId = "BREAK7003")]
        public string ResponseFilesPath => ResponseSnapshotsPath;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="TestCacheDelegatingHandlerBase"/> class that stores response files under
        /// the specified folder.
        /// </summary>
        /// <param name="responseFilesPath">The root folder for response files, absolute or relative to the current directory.</param>
        /// <remarks>
        /// This API is obsolete. Use the <see cref="ResponseSnapshotHandlerBase"/> constructor instead.
        /// </remarks>
        public TestCacheDelegatingHandlerBase(string responseFilesPath) : base(responseFilesPath)
        {
        }

        #endregion

    }

}
