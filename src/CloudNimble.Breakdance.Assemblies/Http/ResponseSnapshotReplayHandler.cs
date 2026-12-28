using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Assemblies.Http
{

    /// <summary>
    /// Represents a <see cref="DelegatingHandler"/> that answers requests with responses read from snapshot files instead of
    /// the network.
    /// </summary>
    /// <example>
    /// <code>
    /// // Create a handler that reads from snapshot files
    /// var handler = new ResponseSnapshotReplayHandler("TestData/Snapshots");
    /// var client = new HttpClient(handler);
    ///
    /// // Requests will be served from snapshot files instead of the network
    /// var response = await client.GetAsync("https://api.example.com/users");
    /// </code>
    /// </example>
    /// <remarks>
    /// Replaying snapshots makes tests deterministic: they run against real response data without calling live endpoints.
    /// Snapshots are usually captured first with <see cref="ResponseSnapshotCaptureHandler"/>.
    /// </remarks>
    public class ResponseSnapshotReplayHandler : ResponseSnapshotHandlerBase
    {

        #region Fields

        /// <summary>
        /// Specifies the delay, in milliseconds, before the first read retry. The delay doubles with each retry.
        /// </summary>
        private const int InitialRetryDelayMs = 25;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the number of times a snapshot read is retried when the file is locked.
        /// </summary>
        /// <value>
        /// The retry count. The default is 3.
        /// </value>
        public int ReadRetryCount { get; set; } = 3;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="ResponseSnapshotReplayHandler"/> class that reads snapshots from the
        /// specified folder.
        /// </summary>
        /// <param name="responseSnapshotsPath">The root folder that contains response snapshot files, absolute or relative to the current directory.</param>
        public ResponseSnapshotReplayHandler(string responseSnapshotsPath) : base(responseSnapshotsPath)
        {
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Asynchronously calls the protected <see cref="SendAsync"/> method, so test projects can call it directly.
        /// </summary>
        /// <param name="request">The request to answer.</param>
        /// <returns>
        /// A task object that, when awaited, produces the response read from the snapshot file.
        /// </returns>
        internal async Task<HttpResponseMessage> SendAsyncInternal(HttpRequestMessage request)
        {
            return await SendAsync(request, new CancellationToken()).ConfigureAwait(false);
        }

        #endregion

        #region Overrides

        /// <summary>
        /// Asynchronously answers the request with a response read from its snapshot file, without calling the network.
        /// </summary>
        /// <param name="request">The request to answer.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces a <see cref="HttpStatusCode.OK"/> response whose content is the snapshot
        /// file's text, with the media type that matches the file's extension.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><see cref="ReadRetryCount"/> is less than zero.</exception>
        /// <exception cref="InvalidOperationException">No snapshot file exists for <paramref name="request"/>.</exception>
        /// <remarks>
        /// A locked snapshot file is retried with an increasing delay, so a replay can run while another process is replacing
        /// the same file. The first retry waits 25 milliseconds, and each later retry doubles that delay.
        /// </remarks>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Ensure.ArgumentNotNull(request, nameof(request));

            if (ReadRetryCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ReadRetryCount), ReadRetryCount, "The read retry count cannot be negative.");
            }

            var pathComponents = GetPathInfo(request, ResponseSnapshotsPath);

            var fullPath = Path.Combine(ResponseSnapshotsPath, pathComponents.DirectoryPath, pathComponents.FilePath);

            if (!File.Exists(fullPath))
            {
                throw new InvalidOperationException($"No response snapshot file could be found at the path: {fullPath}.");
            }

            var fileContent = await ReadFileWithRetryAsync(fullPath, cancellationToken).ConfigureAwait(false);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(fileContent, Encoding.UTF8, GetResponseMediaTypeString(pathComponents.FilePath))
            };
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Asynchronously reads a snapshot file as UTF-8, retrying with a doubling delay while another process holds the file.
        /// </summary>
        /// <param name="fullPath">The full path of the file to read.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the file text.
        /// </returns>
        private async Task<string> ReadFileWithRetryAsync(string fullPath, CancellationToken cancellationToken)
        {
            for (var retryCount = 0; ; retryCount++)
            {
                try
                {
#if NET10_0_OR_GREATER
                    return await File.ReadAllTextAsync(fullPath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
#else
                    return File.ReadAllText(fullPath, Encoding.UTF8);
#endif
                }
                catch (IOException) when (retryCount < ReadRetryCount)
                {
                    await Task.Delay(InitialRetryDelayMs << retryCount, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        #endregion

    }

}
