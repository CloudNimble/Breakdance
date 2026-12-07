using MimeTypes;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace CloudNimble.Breakdance.Assemblies.Http
{

    /// <summary>
    /// Provides the base for handlers that capture HTTP responses to snapshot files and replay them in tests.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A response snapshot is a real HTTP response captured from a live API and stored as a file. Tests that replay snapshots
    /// run against real response data without calling live endpoints or filling third-party services with test data.
    /// </para>
    /// <para>
    /// Use <see cref="ResponseSnapshotCaptureHandler"/> to capture responses from live APIs, then use
    /// <see cref="ResponseSnapshotReplayHandler"/> to replay them in tests.
    /// </para>
    /// </remarks>
    public class ResponseSnapshotHandlerBase : DelegatingHandler
    {

        #region Fields

        /// <summary>
        /// Represents the regular expression that matches characters removed from a snapshot path because a file system does not
        /// allow them.
        /// </summary>
        private static readonly string InvalidCharacterPattern = @"[\/\?&:]";

        /// <summary>
        /// Represents the regular expression that matches grouping characters removed from a snapshot path.
        /// </summary>
        private static readonly string GroupingCharacterPattern = @"[\(\)\,\$]";

        /// <summary>
        /// Represents the regular expression that matches OData <c>$expand</c> segments, which become directories in a snapshot
        /// path.
        /// </summary>
        private static readonly string ExpandSegmentPattern = @"(\$expand=[^\$]+)+";

        #endregion

        #region Properties

        /// <summary>
        /// Gets the root folder where response snapshot files are stored.
        /// </summary>
        /// <value>
        /// The path passed to the constructor, which may be relative to the current directory.
        /// </value>
        public string ResponseSnapshotsPath { get; private set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="ResponseSnapshotHandlerBase"/> class that stores snapshots under the
        /// specified folder.
        /// </summary>
        /// <param name="responseSnapshotsPath">The root folder for response snapshot files, absolute or relative to the current directory.</param>
        /// <example>
        /// <code>
        /// var handler = new ResponseSnapshotReplayHandler("TestData/Snapshots");
        /// var client = new HttpClient(handler);
        /// </code>
        /// </example>
        public ResponseSnapshotHandlerBase(string responseSnapshotsPath)
        {
            ResponseSnapshotsPath = responseSnapshotsPath;
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Converts the request URI of a request into the relative directory and file name of its response snapshot.
        /// </summary>
        /// <param name="request">The request to convert.</param>
        /// <param name="responseSnapshotsPath">The root folder for snapshot files, used to keep the full path within 260 characters.</param>
        /// <returns>
        /// A tuple that contains the snapshot's directory relative to <paramref name="responseSnapshotsPath"/>, which starts with
        /// the host name, and its file name, whose extension comes from the request's <c>Accept</c> header.
        /// </returns>
        /// <exception cref="ArgumentException">The request URI of <paramref name="request"/> has no segments.</exception>
        /// <exception cref="InvalidOperationException">The full path is longer than 260 characters and cannot be shortened by trimming the file name.</exception>
        internal static (string DirectoryPath, string FilePath) GetPathInfo(HttpRequestMessage request, string responseSnapshotsPath)
        {
            string directory;
            string fileName = string.Empty;

            var segmentCount = request.RequestUri.Segments.Length;
            var hasQuery = !string.IsNullOrEmpty(request.RequestUri.Query);

            if (segmentCount == 0)
            {
                throw new ArgumentException(nameof(request), "The specified HttpRequestMessage has an invalid RequestUri.");
            }

            if (segmentCount == 1)
            {
                return (request.RequestUri.DnsSafeHost, $"root{GetFileExtensionString(request)}");
            }

            if (hasQuery)
            {
                directory = JoinSegments(request, segmentCount - 1);

                var query = Regex.Replace(request.RequestUri.Query.Replace("%20", "_"), InvalidCharacterPattern, "");

                var match = Regex.Match(query, ExpandSegmentPattern, RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture);

                fileName = match.Length > 0 ? query.Replace(match.Value, "") : query;

                var matchDirectories = match.Value.Replace("$", "\\");
                directory += matchDirectories;
            }
            else if (request.RequestUri.Segments[segmentCount - 1].StartsWith("$"))
            {
                fileName = Regex.Replace(request.RequestUri.Segments[segmentCount - 1].Replace("%20", "_"), InvalidCharacterPattern, "");

                if (segmentCount > 2)
                {
                    directory = JoinSegments(request, segmentCount - 2);
                }
                else
                {
                    directory = request.RequestUri.DnsSafeHost;
                }
            }
            else
            {
                directory = JoinSegments(request, segmentCount - 1);
            }

            directory = Regex.Replace(directory, GroupingCharacterPattern, "");
            fileName = Regex.Replace(fileName, GroupingCharacterPattern, "");

            // The segments are joined with '\' above, because InvalidCharacterPattern removes '/'. Only Windows reads '\' as a
            // separator, so it becomes this platform's; elsewhere the whole path would be one file name.
            directory = directory.Replace('\\', Path.DirectorySeparatorChar);

            fileName = string.IsNullOrEmpty(fileName) ? "root" : fileName;

            var fullPath = Path.Combine(Path.GetFullPath(responseSnapshotsPath), directory, $"{fileName}{GetFileExtensionString(request)}");

            if (fullPath.Length > 260)
            {
                var correction = fullPath.Length - 260;

                if (fileName.Length >= correction)
                {
                    fileName = fileName.Substring(0, fileName.Length - correction - 1);
                }
                else
                {
                    throw new InvalidOperationException($"Unable to convert the specified URI into a path that can be stored on the file system because the path is too long. Full path = {fullPath}");
                }
            }

            return (directory, $"{fileName}{GetFileExtensionString(request)}");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Joins the segments of the request URI of a request into a path that starts with the host name.
        /// </summary>
        /// <param name="request">The request whose URI segments are joined.</param>
        /// <param name="index">The number of segments to join, after the leading <c>/</c> segment.</param>
        /// <returns>
        /// The host name followed by the joined segments, with characters a file system does not allow removed.
        /// </returns>
        private static string JoinSegments(HttpRequestMessage request, int index)
        {
            var directory = Regex.Replace(string.Join("\\", request.RequestUri.Segments, 1, index).Replace("(", "\\(").Replace("%20", "_"), InvalidCharacterPattern, "");

            return Path.Combine(request.RequestUri.DnsSafeHost, directory ?? "");
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets the media type that matches the extension of a file path.
        /// </summary>
        /// <param name="filePath">The path of the file whose extension is mapped.</param>
        /// <returns>
        /// The media type, such as <c>application/json</c> for a <c>.json</c> file.
        /// </returns>
        public static string GetResponseMediaTypeString(string filePath)
        {
            var extension = Path.GetExtension(filePath);

            return MimeTypeMap.GetMimeType(extension);
        }

        /// <summary>
        /// Gets the file extension that matches the first media type in the <c>Accept</c> header of a request.
        /// </summary>
        /// <param name="request">The request whose <c>Accept</c> header is mapped.</param>
        /// <returns>
        /// The file extension, including the leading period, such as <c>.json</c> for <c>application/json</c>, or an empty string
        /// when the request has no <c>Accept</c> header.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">The first media type in the <c>Accept</c> header is not registered.</exception>
        public static string GetFileExtensionString(HttpRequestMessage request)
        {
            if (request is null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var acceptHeaders = request.Headers?.Accept;

            return MimeTypeMap.GetExtension(acceptHeaders.FirstOrDefault()?.MediaType);
        }

        #endregion

    }

}
