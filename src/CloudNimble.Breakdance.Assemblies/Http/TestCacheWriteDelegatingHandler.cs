using System;

namespace CloudNimble.Breakdance.Assemblies.Http
{

    /// <summary>
    /// Represents a handler that sends requests to the live endpoint and saves each response to a file.
    /// </summary>
    /// <remarks>
    /// This API is obsolete. Use <see cref="ResponseSnapshotCaptureHandler"/> instead. This class will be removed in a future
    /// major version.
    /// </remarks>
    [Obsolete("Use ResponseSnapshotCaptureHandler instead. This class will be removed in a future major version.", DiagnosticId = "BREAK7003")]
    public class TestCacheWriteDelegatingHandler : ResponseSnapshotCaptureHandler
    {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="TestCacheWriteDelegatingHandler"/> class that saves response files under
        /// the specified folder.
        /// </summary>
        /// <param name="responseFilesPath">The root folder for response files, absolute or relative to the current directory.</param>
        /// <remarks>
        /// This API is obsolete. Use the <see cref="ResponseSnapshotCaptureHandler"/> constructor instead.
        /// </remarks>
        public TestCacheWriteDelegatingHandler(string responseFilesPath) : base(responseFilesPath)
        {
        }

        #endregion

    }

}
