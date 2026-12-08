using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// Represents a point-in-time snapshot of the driven page: its pixels, console, network activity, and navigation state. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// var state = await GetCurrentStateAsync();
    /// state.ShouldHaveNoErrors();
    /// await state.SaveAsync();
    /// </code>
    /// </example>
    public sealed class BrowserState
    {

        #region Fields

        /// <summary>
        /// Specifies the serializer options used for the JSON files, which indent their output.
        /// </summary>
        internal static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        #endregion

        #region Properties

        /// <summary>
        /// Gets or initializes a value that indicates whether session history has an entry before the current one.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the page can go back; otherwise, <see langword="false"/>.
        /// </value>
        public bool CanGoBack { get; init; }

        /// <summary>
        /// Gets or initializes a value that indicates whether session history has an entry after the current one.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the page can go forward; otherwise, <see langword="false"/>.
        /// </value>
        public bool CanGoForward { get; init; }

        /// <summary>
        /// Gets or initializes the page's console output.
        /// </summary>
        /// <value>
        /// The console entries, newest last, up to the cap the session keeps. The default is an empty list.
        /// </value>
        public IReadOnlyList<BrowserConsoleEntry> ConsoleLog { get; init; } = [];

        /// <summary>
        /// Gets or initializes the height of the next rendered frame.
        /// </summary>
        /// <value>
        /// The frame height, in device pixels.
        /// </value>
        public int FrameHeight { get; init; }

        /// <summary>
        /// Gets or initializes the width of the next rendered frame.
        /// </summary>
        /// <value>
        /// The frame width, in device pixels.
        /// </value>
        public int FrameWidth { get; init; }

        /// <summary>
        /// Gets or initializes the position of the current entry in session history.
        /// </summary>
        /// <value>
        /// The zero-based index of the current entry.
        /// </value>
        public int HistoryIndex { get; init; }

        /// <summary>
        /// Gets or initializes the network requests the session observed.
        /// </summary>
        /// <value>
        /// The requests in the order they were made. The default is an empty list.
        /// </value>
        public IReadOnlyList<BrowserNetworkEntry> NetworkLog { get; init; } = [];

        /// <summary>
        /// Gets or initializes the screenshot of the current viewport.
        /// </summary>
        /// <value>
        /// The PNG-encoded bytes. The default is an empty array. It is not included in the JSON file.
        /// </value>
        [JsonIgnore]
        public byte[] Screenshot { get; init; } = [];

        /// <summary>
        /// Gets or initializes the horizontal scroll offset of the document.
        /// </summary>
        /// <value>
        /// The offset, in CSS pixels.
        /// </value>
        public double ScrollX { get; init; }

        /// <summary>
        /// Gets or initializes the vertical scroll offset of the document.
        /// </summary>
        /// <value>
        /// The offset, in CSS pixels.
        /// </value>
        public double ScrollY { get; init; }

        /// <summary>
        /// Gets or initializes the HTTP status code of the response the shown document came from.
        /// </summary>
        /// <value>
        /// The status code, such as <see cref="HttpStatusCode.OK"/> or <see cref="HttpStatusCode.NotFound"/>, or
        /// <see langword="null"/> when no document is shown or it did not come over HTTP. The JSON file holds its number.
        /// </value>
        /// <example>
        /// Assert that the app answers an unknown route with its own Not Found page:
        /// <code>
        /// await GoToAsync("/no-such-page");
        /// var state = await GetCurrentStateAsync();
        /// state.StatusCode.Should().Be(HttpStatusCode.NotFound);
        /// await ShouldSeeAsync("h1", containing: "Not Found");
        /// </code>
        /// </example>
        /// <remarks>
        /// A document with an error status still renders its body, as it does in a browser, so <c>GoToAsync</c> to a page that
        /// answers 404 or 500 succeeds and this is where a test reads the status. Only the start page is different: setup fails
        /// when it answers with an error status.
        /// </remarks>
        public HttpStatusCode? StatusCode { get; init; }

        /// <summary>
        /// Gets or initializes the title of the document.
        /// </summary>
        /// <value>
        /// The document title, or <see langword="null"/> if the document has none.
        /// </value>
        public string? Title { get; init; }

        /// <summary>
        /// Gets or initializes the URL of the current document.
        /// </summary>
        /// <value>
        /// The document URL, or <see langword="null"/> if no document is loaded.
        /// </value>
        public string? Url { get; init; }

        /// <summary>
        /// Gets or initializes the height of the viewport.
        /// </summary>
        /// <value>
        /// The viewport height, in CSS pixels.
        /// </value>
        public int ViewportHeight { get; init; }

        /// <summary>
        /// Gets or initializes the width of the viewport.
        /// </summary>
        /// <value>
        /// The viewport width, in CSS pixels.
        /// </value>
        public int ViewportWidth { get; init; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Asynchronously writes <see cref="Screenshot"/> as a PNG file and this instance, without the screenshot, as a JSON file.
        /// </summary>
        /// <param name="directory">The folder to write to, created if missing, or <see langword="null"/> for a <c>browser-state</c> folder under the test host's base directory.</param>
        /// <param name="pattern">The file name stem, which may contain the <c>{object}</c> token (<c>Screenshot</c> or <c>BrowserState</c>) and the <c>{timestamp}</c> token, or <see langword="null"/> for <c>{object}_{timestamp}</c>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the paths of the two files written.
        /// </returns>
        public async Task<IReadOnlyList<string>> SaveAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default)
        {
            var timestamp = UtcTimestamp();
            return await Task.WhenAll(
                SaveScreenshotAsync(directory, pattern, timestamp, cancellationToken),
                SaveBrowserStateAsync(directory, pattern, timestamp, cancellationToken)).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously writes <see cref="ConsoleLog"/> as a JSON file.
        /// </summary>
        /// <param name="directory">The folder to write to, created if missing, or <see langword="null"/> for a <c>browser-state</c> folder under the test host's base directory.</param>
        /// <param name="pattern">The file name stem, which may contain the <c>{object}</c> and <c>{timestamp}</c> tokens, or <see langword="null"/> for <c>{object}_{timestamp}</c>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the path of the file written.
        /// </returns>
        /// <remarks>
        /// When <paramref name="pattern"/> has no <c>{object}</c> token, the file ends in <c>.console.json</c> so it does not collide with the network log.
        /// </remarks>
        public Task<string> SaveConsoleLogAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default) =>
            SaveConsoleLogAsync(directory, pattern, UtcTimestamp(), cancellationToken);

        /// <summary>
        /// Asynchronously writes <see cref="NetworkLog"/> as a JSON file.
        /// </summary>
        /// <param name="directory">The folder to write to, created if missing, or <see langword="null"/> for a <c>browser-state</c> folder under the test host's base directory.</param>
        /// <param name="pattern">The file name stem, which may contain the <c>{object}</c> and <c>{timestamp}</c> tokens, or <see langword="null"/> for <c>{object}_{timestamp}</c>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the path of the file written.
        /// </returns>
        /// <remarks>
        /// When <paramref name="pattern"/> has no <c>{object}</c> token, the file ends in <c>.network.json</c> so it does not collide with the console log.
        /// </remarks>
        public Task<string> SaveNetworkLogAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default) =>
            SaveNetworkLogAsync(directory, pattern, UtcTimestamp(), cancellationToken);

        /// <summary>
        /// Asynchronously writes <see cref="Screenshot"/> as a PNG file.
        /// </summary>
        /// <param name="directory">The folder to write to, created if missing, or <see langword="null"/> for a <c>browser-state</c> folder under the test host's base directory.</param>
        /// <param name="pattern">The file name stem, which may contain the <c>{object}</c> and <c>{timestamp}</c> tokens, or <see langword="null"/> for <c>{object}_{timestamp}</c>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the path of the file written.
        /// </returns>
        public Task<string> SaveScreenshotAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default) =>
            SaveScreenshotAsync(directory, pattern, UtcTimestamp(), cancellationToken);

        /// <summary>
        /// Asserts that the console log has no <c>Error</c> or <c>Critical</c> entries and the network log has no failed requests.
        /// </summary>
        /// <returns>
        /// This instance, so further assertions can be chained.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The console log has an error entry, or a request failed or returned a status code of 400 or higher.
        /// </exception>
        public BrowserState ShouldHaveNoErrors()
        {
            var errors = ConsoleLog
                .Where(entry => entry.Level is "Error" or "Critical")
                .Select(entry => entry.Message)
                .ToList();
            var failed = NetworkLog
                .Where(entry => entry.Error is not null || entry.StatusCode is >= HttpStatusCode.BadRequest)
                .Select(entry => $"{entry.Method} {entry.Url} {(int?)entry.StatusCode} {entry.Error}")
                .ToList();
            if (errors.Count == 0 && failed.Count == 0)
            {
                return this;
            }

            throw new InvalidOperationException(
                $"Page had errors.{Environment.NewLine}Console: {string.Join("; ", errors)}{Environment.NewLine}Network: {string.Join("; ", failed)}");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Resolves the folder to write to and creates it if it is missing.
        /// </summary>
        /// <param name="directory">The requested folder, or <see langword="null"/> for a <c>browser-state</c> folder under the test host's base directory.</param>
        /// <returns>
        /// The path of the folder to write to.
        /// </returns>
        internal static string EnsureDirectory(string? directory)
        {
            directory ??= Path.Combine(AppContext.BaseDirectory, "browser-state");
            Directory.CreateDirectory(directory);
            return directory;
        }

        /// <summary>
        /// Gets the file extension for a named artifact.
        /// </summary>
        /// <param name="pattern">The file name stem pattern, or <see langword="null"/> for the default.</param>
        /// <param name="objectName">The name of the artifact, such as <c>Screenshot</c> or <c>ConsoleLog</c>.</param>
        /// <returns>
        /// The extension, including the leading dot.
        /// </returns>
        /// <remarks>
        /// <c>Screenshot</c> uses <c>.png</c> and <c>BrowserState</c> uses <c>.json</c>. The console and network logs use <c>.json</c> when
        /// the stem contains <c>{object}</c>, and <c>.console.json</c> or <c>.network.json</c> otherwise.
        /// </remarks>
        internal static string ExtensionFor(string? pattern, string objectName)
        {
            if (objectName == nameof(Screenshot))
            {
                return ".png";
            }

            if (objectName == nameof(BrowserState))
            {
                return ".json";
            }

            var template = pattern ?? "{object}_{timestamp}";
            if (template.Contains("{object}", StringComparison.OrdinalIgnoreCase))
            {
                return ".json";
            }

            return objectName == nameof(ConsoleLog) ? ".console.json" : ".network.json";
        }

        /// <summary>
        /// Builds a file name stem by replacing the tokens in <paramref name="pattern"/>.
        /// </summary>
        /// <param name="pattern">The pattern, which may contain <c>{object}</c> and <c>{timestamp}</c>, or <see langword="null"/> for <c>{object}_{timestamp}</c>.</param>
        /// <param name="objectName">The value for the <c>{object}</c> token.</param>
        /// <param name="timestamp">The value for the <c>{timestamp}</c> token.</param>
        /// <returns>
        /// The stem with both tokens replaced.
        /// </returns>
        internal static string ResolveStem(string? pattern, string objectName, string timestamp) =>
            (pattern ?? "{object}_{timestamp}")
                .Replace("{object}", objectName, StringComparison.OrdinalIgnoreCase)
                .Replace("{timestamp}", timestamp, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Asynchronously writes this instance as a JSON file, without <see cref="Screenshot"/>, using a shared timestamp.
        /// </summary>
        /// <param name="directory">The folder to write to, or <see langword="null"/> for the default.</param>
        /// <param name="pattern">The file name stem pattern, or <see langword="null"/> for the default.</param>
        /// <param name="timestamp">The value for the <c>{timestamp}</c> token, shared by the files of one save.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the path of the file written.
        /// </returns>
        internal async Task<string> SaveBrowserStateAsync(string? directory, string? pattern, string timestamp, CancellationToken cancellationToken)
        {
            var path = Path.Combine(EnsureDirectory(directory), ResolveStem(pattern, nameof(BrowserState), timestamp) + ExtensionFor(pattern, nameof(BrowserState)));
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(this, JsonOptions), cancellationToken).ConfigureAwait(false);
            return path;
        }

        /// <summary>
        /// Asynchronously writes <see cref="ConsoleLog"/> as a JSON file using a shared timestamp.
        /// </summary>
        /// <param name="directory">The folder to write to, or <see langword="null"/> for the default.</param>
        /// <param name="pattern">The file name stem pattern, or <see langword="null"/> for the default.</param>
        /// <param name="timestamp">The value for the <c>{timestamp}</c> token, shared by the files of one save.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the path of the file written.
        /// </returns>
        internal async Task<string> SaveConsoleLogAsync(string? directory, string? pattern, string timestamp, CancellationToken cancellationToken)
        {
            var path = Path.Combine(EnsureDirectory(directory), ResolveStem(pattern, nameof(ConsoleLog), timestamp) + ExtensionFor(pattern, nameof(ConsoleLog)));
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(ConsoleLog, JsonOptions), cancellationToken).ConfigureAwait(false);
            return path;
        }

        /// <summary>
        /// Asynchronously writes <see cref="NetworkLog"/> as a JSON file using a shared timestamp.
        /// </summary>
        /// <param name="directory">The folder to write to, or <see langword="null"/> for the default.</param>
        /// <param name="pattern">The file name stem pattern, or <see langword="null"/> for the default.</param>
        /// <param name="timestamp">The value for the <c>{timestamp}</c> token, shared by the files of one save.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the path of the file written.
        /// </returns>
        internal async Task<string> SaveNetworkLogAsync(string? directory, string? pattern, string timestamp, CancellationToken cancellationToken)
        {
            var path = Path.Combine(EnsureDirectory(directory), ResolveStem(pattern, nameof(NetworkLog), timestamp) + ExtensionFor(pattern, nameof(NetworkLog)));
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(NetworkLog, JsonOptions), cancellationToken).ConfigureAwait(false);
            return path;
        }

        /// <summary>
        /// Asynchronously writes <see cref="Screenshot"/> as a PNG file using a shared timestamp.
        /// </summary>
        /// <param name="directory">The folder to write to, or <see langword="null"/> for the default.</param>
        /// <param name="pattern">The file name stem pattern, or <see langword="null"/> for the default.</param>
        /// <param name="timestamp">The value for the <c>{timestamp}</c> token, shared by the files of one save.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the path of the file written.
        /// </returns>
        internal async Task<string> SaveScreenshotAsync(string? directory, string? pattern, string timestamp, CancellationToken cancellationToken)
        {
            var path = Path.Combine(EnsureDirectory(directory), ResolveStem(pattern, nameof(Screenshot), timestamp) + ExtensionFor(pattern, nameof(Screenshot)));
            await File.WriteAllBytesAsync(path, Screenshot, cancellationToken).ConfigureAwait(false);
            return path;
        }

        /// <summary>
        /// Gets the current UTC time formatted for the <c>{timestamp}</c> token.
        /// </summary>
        /// <returns>
        /// The current time in the <c>yyyyMMddTHHmmssfffZ</c> format.
        /// </returns>
        internal static string UtcTimestamp() => DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");

        #endregion

    }

}
