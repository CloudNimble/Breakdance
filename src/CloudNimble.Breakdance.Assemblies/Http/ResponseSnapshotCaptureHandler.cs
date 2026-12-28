using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Assemblies.Http
{

    /// <summary>
    /// Represents a <see cref="DelegatingHandler"/> that sends requests to the live endpoint and saves each response as a
    /// snapshot file.
    /// </summary>
    /// <example>
    /// <code>
    /// // Create a handler that captures responses to snapshot files
    /// var innerHandler = new HttpClientHandler();
    /// var captureHandler = new ResponseSnapshotCaptureHandler("TestData/Snapshots")
    /// {
    ///     InnerHandler = innerHandler
    /// };
    /// var client = new HttpClient(captureHandler);
    ///
    /// // Requests go to the real endpoint, responses are saved as snapshots
    /// var response = await client.GetAsync("https://api.example.com/users");
    /// </code>
    /// </example>
    /// <remarks>
    /// Use this handler to record responses from third-party APIs, then use <see cref="ResponseSnapshotReplayHandler"/> to
    /// replay them in tests without calling the live endpoints. Set <see cref="DelegatingHandler.InnerHandler"/> to the handler
    /// that sends requests to the network.
    /// </remarks>
    public class ResponseSnapshotCaptureHandler : ResponseSnapshotHandlerBase
    {

        #region Fields

        /// <summary>
        /// Specifies the number of times a write is retried when the snapshot file is locked.
        /// </summary>
        private const int MaxRetryAttempts = 5;

        /// <summary>
        /// Specifies the delay, in milliseconds, before the first retry. The delay doubles with each retry.
        /// </summary>
        private const int InitialRetryDelayMs = 50;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="ResponseSnapshotCaptureHandler"/> class that saves snapshots under the
        /// specified folder.
        /// </summary>
        /// <param name="responseSnapshotsPath">The root folder for response snapshot files, absolute or relative to the current directory.</param>
        public ResponseSnapshotCaptureHandler(string responseSnapshotsPath) : base(responseSnapshotsPath)
        {
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Asynchronously calls the protected <see cref="SendAsync"/> method, so test projects can call it directly.
        /// </summary>
        /// <param name="request">The request to send.</param>
        /// <returns>
        /// A task object that, when awaited, produces the response from the live endpoint.
        /// </returns>
        internal async Task<HttpResponseMessage> SendAsyncInternal(HttpRequestMessage request)
        {
            return await SendAsync(request, new CancellationToken()).ConfigureAwait(false);
        }

        #endregion

        #region Overrides

        /// <summary>
        /// Asynchronously sends the request to the live endpoint and saves the response content as a snapshot file.
        /// </summary>
        /// <param name="request">The request to send.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the response from the live endpoint.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
        /// <remarks>
        /// The snapshot is written to a path built from the request URI and <c>Accept</c> header under
        /// <see cref="ResponseSnapshotHandlerBase.ResponseSnapshotsPath"/>. The content is written to a temporary file and then
        /// replaces the snapshot, so a reader never sees a partial file. A locked file is retried with an increasing delay, so
        /// several test assemblies can capture at once. When the inner handler returns <see langword="null"/>, nothing is saved.
        /// </remarks>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Ensure.ArgumentNotNull(request, nameof(request));

            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (response is null)
            {
                // The inner handler returned null - nothing to capture
                return response;
            }

            var (DirectoryPath, FilePath) = GetPathInfo(request, ResponseSnapshotsPath);

            var folderPath = Path.Combine(ResponseSnapshotsPath, DirectoryPath);
            Directory.CreateDirectory(folderPath);

            var fullPath = Path.Combine(ResponseSnapshotsPath, DirectoryPath, FilePath);

            var fileContent = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            await WriteFileWithRetryAsync(fullPath, fileContent, cancellationToken).ConfigureAwait(false);

            return response;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Asynchronously writes text to a temporary file and replaces the snapshot, retrying with a doubling delay while
        /// another process holds the snapshot file.
        /// </summary>
        /// <param name="fullPath">The full path of the snapshot file to replace.</param>
        /// <param name="content">The text to write.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous write operation.
        /// </returns>
        private static async Task WriteFileWithRetryAsync(string fullPath, string content, CancellationToken cancellationToken)
        {
            var tempPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";

            try
            {
#if NET10_0_OR_GREATER
                await File.WriteAllTextAsync(tempPath, content, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
#else
                File.WriteAllText(tempPath, content, Encoding.UTF8);
#endif

                for (var retryCount = 0; ; retryCount++)
                {
                    try
                    {
                        if (File.Exists(fullPath))
                        {
                            File.Replace(tempPath, fullPath, destinationBackupFileName: null);
                        }
                        else
                        {
                            File.Move(tempPath, fullPath);
                        }

                        return;
                    }
                    catch (IOException) when (retryCount < MaxRetryAttempts)
                    {
                        await Task.Delay(InitialRetryDelayMs << retryCount, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        #endregion

    }

}
