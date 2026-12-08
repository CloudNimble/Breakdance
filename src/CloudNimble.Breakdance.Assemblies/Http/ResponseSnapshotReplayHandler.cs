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
        /// <exception cref="InvalidOperationException">No snapshot file exists for <paramref name="request"/>.</exception>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Ensure.ArgumentNotNull(request, nameof(request));

            var pathComponents = GetPathInfo(request, ResponseSnapshotsPath);

            var fullPath = Path.Combine(ResponseSnapshotsPath, pathComponents.DirectoryPath, pathComponents.FilePath);

            if (!File.Exists(fullPath))
            {
                throw new InvalidOperationException($"No response snapshot file could be found at the path: {fullPath}.");
            }

#if NET10_0_OR_GREATER
            var fileContent = await File.ReadAllTextAsync(fullPath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
#else
            var fileContent = File.ReadAllText(fullPath, Encoding.UTF8);
#endif

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(fileContent, Encoding.UTF8, GetResponseMediaTypeString(pathComponents.FilePath))
            };

            var taskCompletionSource = new TaskCompletionSource<HttpResponseMessage>();
            taskCompletionSource.SetResult(response);

            return await taskCompletionSource.Task.ConfigureAwait(false);
        }

        #endregion

    }

}
