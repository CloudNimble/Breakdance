using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// A point-in-time snapshot of the driven page: pixels, console, network, and navigation.
    /// </summary>
    public sealed class BrowserState
    {

        #region Fields

        internal static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        #endregion

        #region Properties

        /// <summary>
        /// Whether session history has an entry before the current one.
        /// </summary>
        public bool CanGoBack { get; init; }

        /// <summary>
        /// Whether session history has an entry after the current one.
        /// </summary>
        public bool CanGoForward { get; init; }

        /// <summary>
        /// Page console lines, newest last, capped by the session.
        /// </summary>
        public IReadOnlyList<BrowserConsoleEntry> ConsoleLog { get; init; } = [];

        /// <summary>
        /// Pixel height of the next CPU frame.
        /// </summary>
        public int FrameHeight { get; init; }

        /// <summary>
        /// Pixel width of the next CPU frame.
        /// </summary>
        public int FrameWidth { get; init; }

        /// <summary>
        /// Zero-based index of the current session-history entry.
        /// </summary>
        public int HistoryIndex { get; init; }

        /// <summary>
        /// Network requests observed by the session.
        /// </summary>
        public IReadOnlyList<BrowserNetworkEntry> NetworkLog { get; init; } = [];

        /// <summary>
        /// PNG of the current viewport.
        /// </summary>
        [JsonIgnore]
        public byte[] Screenshot { get; init; } = [];

        /// <summary>
        /// Horizontal document scroll offset in CSS pixels.
        /// </summary>
        public double ScrollX { get; init; }

        /// <summary>
        /// Vertical document scroll offset in CSS pixels.
        /// </summary>
        public double ScrollY { get; init; }

        /// <summary>
        /// Document title.
        /// </summary>
        public string? Title { get; init; }

        /// <summary>
        /// Current document URL.
        /// </summary>
        public string? Url { get; init; }

        /// <summary>
        /// Viewport height in CSS pixels.
        /// </summary>
        public int ViewportHeight { get; init; }

        /// <summary>
        /// Viewport width in CSS pixels.
        /// </summary>
        public int ViewportWidth { get; init; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Writes the screenshot as a PNG and this instance as JSON (screenshot omitted) using
        /// <c>{object}_{timestamp}</c> as the default file stem.
        /// </summary>
        /// <param name="directory">Destination folder. Created when missing. Defaults to <c>browser-state</c> under the test host.</param>
        /// <param name="pattern">File stem pattern. Tokens: <c>{object}</c> (Screenshot, BrowserState) and <c>{timestamp}</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Paths of the files that were written.</returns>
        public async Task<IReadOnlyList<string>> SaveAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default)
        {
            var timestamp = UtcTimestamp();
            return await Task.WhenAll(
                SaveScreenshotAsync(directory, pattern, timestamp, cancellationToken),
                SaveBrowserStateAsync(directory, pattern, timestamp, cancellationToken)).ConfigureAwait(false);
        }

        /// <summary>
        /// Writes <see cref="ConsoleLog"/> as JSON.
        /// </summary>
        /// <param name="directory">Destination folder. Created when missing. Defaults to <c>browser-state</c> under the test host.</param>
        /// <param name="pattern">File stem pattern. Tokens: <c>{object}</c>, <c>{timestamp}</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The file that was written.</returns>
        public Task<string> SaveConsoleLogAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default) =>
            SaveConsoleLogAsync(directory, pattern, UtcTimestamp(), cancellationToken);

        /// <summary>
        /// Writes <see cref="NetworkLog"/> as JSON.
        /// </summary>
        /// <param name="directory">Destination folder. Created when missing. Defaults to <c>browser-state</c> under the test host.</param>
        /// <param name="pattern">File stem pattern. Tokens: <c>{object}</c>, <c>{timestamp}</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The file that was written.</returns>
        public Task<string> SaveNetworkLogAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default) =>
            SaveNetworkLogAsync(directory, pattern, UtcTimestamp(), cancellationToken);

        /// <summary>
        /// Writes <see cref="Screenshot"/> as a PNG.
        /// </summary>
        /// <param name="directory">Destination folder. Created when missing. Defaults to <c>browser-state</c> under the test host.</param>
        /// <param name="pattern">File stem pattern. Tokens: <c>{object}</c>, <c>{timestamp}</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The file that was written.</returns>
        public Task<string> SaveScreenshotAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default) =>
            SaveScreenshotAsync(directory, pattern, UtcTimestamp(), cancellationToken);

        /// <summary>
        /// Asserts that the console has no error-level lines and the network log has no failed requests.
        /// </summary>
        /// <returns>This instance.</returns>
        public BrowserState ShouldHaveNoErrors()
        {
            var errors = ConsoleLog
                .Where(entry => entry.Level is "Error" or "Critical")
                .Select(entry => entry.Message)
                .ToList();
            var failed = NetworkLog
                .Where(entry => entry.Error is not null || entry.StatusCode is >= 400)
                .Select(entry => $"{entry.Method} {entry.Url} {entry.StatusCode} {entry.Error}")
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
        /// Resolves the destination folder, creating it when missing.
        /// </summary>
        /// <param name="directory">Optional destination.</param>
        /// <returns>The folder to write into.</returns>
        internal static string EnsureDirectory(string? directory)
        {
            directory ??= Path.Combine(AppContext.BaseDirectory, "browser-state");
            Directory.CreateDirectory(directory);
            return directory;
        }

        /// <summary>
        /// File extension for a named artifact. Screenshot is <c>.png</c>. BrowserState is
        /// <c>.json</c>. Console and network share <c>.json</c> when <c>{object}</c> is in the
        /// stem, otherwise they use distinct suffixes.
        /// </summary>
        /// <param name="pattern">Stem pattern.</param>
        /// <param name="objectName">Artifact name.</param>
        /// <returns>The extension, including the leading dot.</returns>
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
        /// Builds a file stem from <paramref name="pattern"/>.
        /// </summary>
        /// <param name="pattern">Optional pattern with <c>{object}</c> and <c>{timestamp}</c>.</param>
        /// <param name="objectName">Token value for <c>{object}</c>.</param>
        /// <param name="timestamp">Token value for <c>{timestamp}</c>.</param>
        /// <returns>The resolved stem.</returns>
        internal static string ResolveStem(string? pattern, string objectName, string timestamp) =>
            (pattern ?? "{object}_{timestamp}")
                .Replace("{object}", objectName, StringComparison.OrdinalIgnoreCase)
                .Replace("{timestamp}", timestamp, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Writes this instance as JSON, omitting <see cref="Screenshot"/>.
        /// </summary>
        /// <param name="directory">Destination folder.</param>
        /// <param name="pattern">File stem pattern.</param>
        /// <param name="timestamp">Shared timestamp token.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The file that was written.</returns>
        internal async Task<string> SaveBrowserStateAsync(string? directory, string? pattern, string timestamp, CancellationToken cancellationToken)
        {
            var path = Path.Combine(EnsureDirectory(directory), ResolveStem(pattern, nameof(BrowserState), timestamp) + ExtensionFor(pattern, nameof(BrowserState)));
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(this, JsonOptions), cancellationToken).ConfigureAwait(false);
            return path;
        }

        /// <summary>
        /// Writes <see cref="ConsoleLog"/> using a shared timestamp.
        /// </summary>
        /// <param name="directory">Destination folder.</param>
        /// <param name="pattern">File stem pattern.</param>
        /// <param name="timestamp">Shared timestamp token.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The file that was written.</returns>
        internal async Task<string> SaveConsoleLogAsync(string? directory, string? pattern, string timestamp, CancellationToken cancellationToken)
        {
            var path = Path.Combine(EnsureDirectory(directory), ResolveStem(pattern, nameof(ConsoleLog), timestamp) + ExtensionFor(pattern, nameof(ConsoleLog)));
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(ConsoleLog, JsonOptions), cancellationToken).ConfigureAwait(false);
            return path;
        }

        /// <summary>
        /// Writes <see cref="NetworkLog"/> using a shared timestamp.
        /// </summary>
        /// <param name="directory">Destination folder.</param>
        /// <param name="pattern">File stem pattern.</param>
        /// <param name="timestamp">Shared timestamp token.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The file that was written.</returns>
        internal async Task<string> SaveNetworkLogAsync(string? directory, string? pattern, string timestamp, CancellationToken cancellationToken)
        {
            var path = Path.Combine(EnsureDirectory(directory), ResolveStem(pattern, nameof(NetworkLog), timestamp) + ExtensionFor(pattern, nameof(NetworkLog)));
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(NetworkLog, JsonOptions), cancellationToken).ConfigureAwait(false);
            return path;
        }

        /// <summary>
        /// Writes <see cref="Screenshot"/> using a shared timestamp.
        /// </summary>
        /// <param name="directory">Destination folder.</param>
        /// <param name="pattern">File stem pattern.</param>
        /// <param name="timestamp">Shared timestamp token.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The file that was written.</returns>
        internal async Task<string> SaveScreenshotAsync(string? directory, string? pattern, string timestamp, CancellationToken cancellationToken)
        {
            var path = Path.Combine(EnsureDirectory(directory), ResolveStem(pattern, nameof(Screenshot), timestamp) + ExtensionFor(pattern, nameof(Screenshot)));
            await File.WriteAllBytesAsync(path, Screenshot, cancellationToken).ConfigureAwait(false);
            return path;
        }

        /// <summary>
        /// UTC timestamp token <c>yyyyMMddTHHmmssfffZ</c>.
        /// </summary>
        /// <returns>The timestamp string.</returns>
        internal static string UtcTimestamp() => DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");

        #endregion

    }

}
