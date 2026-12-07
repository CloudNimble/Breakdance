using CloudNimble.Breakdance.Assemblies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Starling.Common;
using Starling.Css.Properties;
using Starling.Engine;
using Starling.Engine.Accessibility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// Hosts an ASP.NET Core app on loopback Kestrel and drives it with Starling <see cref="PageSession"/>.
    /// </summary>
    /// <remarks>
    /// Set <see cref="ConfigureApp"/> (and optionally <see cref="ConfigureHost"/>) before
    /// <see cref="TestSetupAsync"/>. Setup starts the host, navigates, and calls
    /// <see cref="WaitUntilReadyAsync"/>. Tests then call <see cref="TypeAsync"/> and
    /// <see cref="ClickAsync"/>; they do not manage the page session or the event loop.
    /// Blazor Interactive Server tests inherit this type and wait for a circuit.
    /// </remarks>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class HomeTests : AspNetCoreHeadlessBreakdanceTestBase
    /// {
    ///     public HomeTests()
    ///     {
    ///         ConfigureApp = app => app.MapGet("/", () => Results.Content(html, "text/html"));
    ///     }
    ///
    ///     [TestInitialize]
    ///     public Task SetupAsync() => TestSetupAsync();
    ///
    ///     [TestCleanup]
    ///     public Task TearDownAsync() => TestTearDownAsync();
    ///
    ///     [TestMethod]
    ///     public async Task Home_ShowsHeading()
    ///     {
    ///         await ShouldSeeAsync("h1", containing: "Home");
    ///     }
    /// }
    /// </code>
    /// </example>
    public class AspNetCoreHeadlessBreakdanceTestBase : BreakdanceTestBase
    {

        #region Fields

        private WebApplication? app;

        private PageSession? page;

        #endregion

        #region Properties

        /// <summary>
        /// Loopback URL of the Kestrel host after <see cref="TestSetupAsync"/>.
        /// </summary>
        public Uri? AppUrl { get; internal set; }

        /// <summary>
        /// The <see cref="WebApplicationOptions.ApplicationName"/> used when the host is built.
        /// Defaults to the test class assembly name.
        /// </summary>
        public string? ApplicationName { get; set; }

        /// <summary>
        /// Configures the <see cref="WebApplication"/> after it is built and before it starts.
        /// Map endpoints here.
        /// </summary>
        public Action<WebApplication>? ConfigureApp { get; set; }

        /// <summary>
        /// Configures the <see cref="WebApplicationBuilder"/> before the host is built.
        /// </summary>
        public Action<WebApplicationBuilder>? ConfigureHost { get; set; }

        /// <summary>
        /// Whether a Starling page session is open.
        /// </summary>
        protected internal bool HasPage => page is not null;

        /// <summary>
        /// The running Kestrel application, when the host has started.
        /// </summary>
        internal WebApplication? HostApplication => app;

        /// <summary>
        /// When true, Starling refuses document navigations the page starts (links, forms). Host
        /// <see cref="GoToAsync"/>, <see cref="BackAsync"/> and <see cref="ReloadAsync"/> still load.
        /// Set this before <see cref="TestSetupAsync"/>.
        /// </summary>
        public bool RefuseAppNavigations { get; set; }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override T GetKeyedService<T>(string key) where T : class =>
            HostApplication?.Services.GetKeyedService<T>(key) ?? base.GetKeyedService<T>(key);

        /// <inheritdoc />
        public override IEnumerable<T> GetKeyedServices<T>(string key) where T : class =>
            HostApplication?.Services.GetKeyedServices<T>(key) ?? base.GetKeyedServices<T>(key);

        /// <inheritdoc />
        public override T GetService<T>() where T : class =>
            HostApplication?.Services.GetService<T>() ?? base.GetService<T>();

        /// <inheritdoc />
        public override IEnumerable<T> GetServices<T>() where T : class =>
            HostApplication?.Services.GetServices<T>() ?? base.GetServices<T>();

        /// <summary>
        /// Returns the accessibility tree of the current page.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The root accessibility node.</returns>
        public virtual async Task<HeadlessAccessibilityNode> AccessibilityTreeAsync(CancellationToken cancellationToken = default)
        {
            var tree = await RequirePage().GetAccessibilityTreeAsync(cancellationToken).ConfigureAwait(false);
            return MapAccessibility(tree);
        }

        /// <summary>
        /// Goes back in session history and waits until the page is ready again.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <exception cref="InvalidOperationException">Session history is at the first entry.</exception>
        public virtual async Task BackAsync(CancellationToken cancellationToken = default)
        {
            var session = RequirePage();
            var pageState = await session.GetStateAsync(cancellationToken).ConfigureAwait(false);
            if (!pageState.CanGoBack)
            {
                throw new InvalidOperationException($"{nameof(BackAsync)} failed: no history entry in that direction.");
            }

            OnNavigationStarting();
            var load = await session.BackAsync(cancellationToken).ConfigureAwait(false);
            ThrowIfNavigationFailed(load, nameof(BackAsync));
            await session.WaitForResourceFetchesAsync(cancellationToken).ConfigureAwait(false);
            await OnNavigatedAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Clicks a checkbox or radio so it becomes checked.
        /// </summary>
        /// <param name="selector">CSS selector.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual Task CheckAsync(string selector, CancellationToken cancellationToken = default) =>
            ClickAsync(selector, cancellationToken);

        /// <summary>
        /// Clicks the first node matching <paramref name="selector"/> and pumps the page.
        /// Page-started navigations that <see cref="RefuseAppNavigations"/> blocks keep the current document.
        /// </summary>
        /// <param name="selector">CSS selector.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task ClickAsync(string selector, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            OnPageActionStarting();
            var session = RequirePage();
            var result = await session.ClickAsync(selector, cancellationToken).ConfigureAwait(false);
            await CompleteClickAsync(result, nameof(ClickAsync), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Clicks at a viewport point in CSS pixels.
        /// </summary>
        /// <param name="x">Horizontal coordinate.</param>
        /// <param name="y">Vertical coordinate.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="x"/> or <paramref name="y"/> is not finite, is negative, or falls outside the viewport.</exception>
        public virtual async Task ClickAtAsync(double x, double y, CancellationToken cancellationToken = default)
        {
            ThrowIfInvalidCoordinate(x, nameof(x));
            ThrowIfInvalidCoordinate(y, nameof(y));
            OnPageActionStarting();
            var session = RequirePage();
            var pageState = await session.GetStateAsync(cancellationToken).ConfigureAwait(false);
            if (x >= pageState.Viewport.Width)
            {
                throw new ArgumentOutOfRangeException(nameof(x), x, $"X must be inside the viewport (width {pageState.Viewport.Width}).");
            }

            if (y >= pageState.Viewport.Height)
            {
                throw new ArgumentOutOfRangeException(nameof(y), y, $"Y must be inside the viewport (height {pageState.Viewport.Height}).");
            }

            var result = await session.ClickAsync(x, y, cancellationToken).ConfigureAwait(false);
            await CompleteClickAsync(result, nameof(ClickAtAsync), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Goes forward in session history and waits until the page is ready again.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <exception cref="InvalidOperationException">Session history is at the last entry.</exception>
        public virtual async Task ForwardAsync(CancellationToken cancellationToken = default)
        {
            var session = RequirePage();
            var pageState = await session.GetStateAsync(cancellationToken).ConfigureAwait(false);
            if (!pageState.CanGoForward)
            {
                throw new InvalidOperationException($"{nameof(ForwardAsync)} failed: no history entry in that direction.");
            }

            OnNavigationStarting();
            var load = await session.ForwardAsync(cancellationToken).ConfigureAwait(false);
            ThrowIfNavigationFailed(load, nameof(ForwardAsync));
            await session.WaitForResourceFetchesAsync(cancellationToken).ConfigureAwait(false);
            await OnNavigatedAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Captures screenshot, console, network, URL, title, viewport, and scroll.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The snapshot.</returns>
        public virtual async Task<BrowserState> GetCurrentStateAsync(CancellationToken cancellationToken = default)
        {
            var session = RequirePage();
            var pageState = await session.GetStateAsync(cancellationToken).ConfigureAwait(false);
            var frame = await session.GetFrameSizeAsync(cancellationToken).ConfigureAwait(false);
            var console = await session.GetConsoleAsync(cancellationToken).ConfigureAwait(false);
            var network = await session.GetNetworkAsync(cancellationToken).ConfigureAwait(false);
            var png = await ScreenshotAsync(cancellationToken).ConfigureAwait(false);
            return new BrowserState
            {
                Screenshot = png,
                ConsoleLog = [.. console.Select(entry => new BrowserConsoleEntry(entry.Timestamp, entry.Level.ToString(), entry.Message))],
                NetworkLog = [.. network.Select(entry => new BrowserNetworkEntry(entry.Url, entry.Method, entry.StatusCode, entry.Duration, entry.Error))],
                CanGoBack = pageState.CanGoBack,
                CanGoForward = pageState.CanGoForward,
                Url = pageState.Url,
                Title = pageState.Title,
                HistoryIndex = pageState.HistoryIndex,
                ViewportWidth = pageState.Viewport.Width,
                ViewportHeight = pageState.Viewport.Height,
                ScrollX = pageState.ScrollX,
                ScrollY = pageState.ScrollY,
                FrameWidth = frame.Width,
                FrameHeight = frame.Height
            };
        }

        /// <summary>
        /// Navigates to <paramref name="path"/> relative to <see cref="AppUrl"/> and waits until the page is ready.
        /// </summary>
        /// <param name="path">Absolute URL or path from the app root.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task GoToAsync(string path, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            var session = RequirePage();
            ArgumentNullException.ThrowIfNull(AppUrl);
            var url = ResolveUrl(AppUrl, path);
            OnNavigationStarting();
            var load = await session.NavigateAsync(url.ToString(), cancellationToken).ConfigureAwait(false);
            ThrowIfNavigationFailed(load, nameof(GoToAsync));
            await session.WaitForResourceFetchesAsync(cancellationToken).ConfigureAwait(false);
            await OnNavigatedAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Moves the pointer over the first node matching <paramref name="selector"/> so <c>:hover</c> styles apply.
        /// </summary>
        /// <param name="selector">CSS selector.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task HoverAsync(string selector, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            var (x, y) = await HitPointAsync(selector, cancellationToken).ConfigureAwait(false);
            await RequirePage().MoveAsync(x, y, cancellationToken).ConfigureAwait(false);
            await PumpAsync(5, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Presses a key on the focused element. Use <c>Enter</c>, <c>Tab</c>, <c>Escape</c>, <c>Backspace</c>.
        /// </summary>
        /// <param name="key">Key name or a single character.</param>
        /// <param name="shift">Whether Shift is held.</param>
        /// <param name="ctrl">Whether Control is held.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task PressAsync(string key, bool shift = false, bool ctrl = false, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            OnPageActionStarting();
            await RequirePage().PressKeyAsync(key, shift, ctrl, alt: false, meta: false, cancellationToken).ConfigureAwait(false);
            await AfterPageActionAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Queries the current page. Prefer <see cref="ShouldSeeAsync"/> in tests.
        /// </summary>
        /// <param name="selector">CSS selector.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Matching nodes.</returns>
        public virtual async Task<IReadOnlyList<HeadlessElement>> QueryAsync(string selector, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            var hits = await RequirePage().QueryAsync(selector, cancellationToken).ConfigureAwait(false);
            return [.. hits.Select(hit => new HeadlessElement
            {
                Html = hit.Html,
                Id = hit.Id,
                TagName = hit.TagName,
                Text = hit.Text,
                Value = hit.Value
            })];
        }

        /// <summary>
        /// Page console lines from the current session.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Console entries, newest last.</returns>
        protected internal async Task<IReadOnlyList<BrowserConsoleEntry>> ReadConsoleAsync(CancellationToken cancellationToken = default)
        {
            var console = await RequirePage().GetConsoleAsync(cancellationToken).ConfigureAwait(false);
            return [.. console.Select(entry => new BrowserConsoleEntry(entry.Timestamp, entry.Level.ToString(), entry.Message))];
        }

        /// <summary>
        /// Reloads the current document and waits until the page is ready.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task ReloadAsync(CancellationToken cancellationToken = default)
        {
            var session = RequirePage();
            OnNavigationStarting();
            var load = await session.ReloadAsync(cancellationToken).ConfigureAwait(false);
            ThrowIfNavigationFailed(load, nameof(ReloadAsync));
            await session.WaitForResourceFetchesAsync(cancellationToken).ConfigureAwait(false);
            await OnNavigatedAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Sets the viewport in CSS pixels.
        /// </summary>
        /// <param name="width">Width in CSS pixels.</param>
        /// <param name="height">Height in CSS pixels.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> or <paramref name="height"/> is not positive.</exception>
        public virtual async Task ResizeAsync(int width, int height, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
            await RequirePage().ResizeAsync(new ViewportSize(width, height), cancellationToken).ConfigureAwait(false);
            await PumpAsync(5, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Captures <see cref="GetCurrentStateAsync"/> and writes screenshot, console, and network files.
        /// </summary>
        /// <param name="directory">Destination folder. Defaults to <c>browser-state</c> under the test host.</param>
        /// <param name="pattern">File stem pattern. Tokens: <c>{object}</c>, <c>{timestamp}</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Paths of the files that were written.</returns>
        public virtual async Task<IReadOnlyList<string>> SaveCurrentStateAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default)
        {
            var state = await GetCurrentStateAsync(cancellationToken).ConfigureAwait(false);
            return await state.SaveAsync(directory, pattern, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Captures the current viewport as a PNG.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>PNG bytes of the current viewport.</returns>
        public virtual async Task<byte[]> ScreenshotAsync(CancellationToken cancellationToken = default)
        {
            using var frame = await RequirePage().RenderAsync(cancellationToken).ConfigureAwait(false);
            using var image = Image.LoadPixelData<Rgba32>(frame.Rgba, frame.Width, frame.Height);
            using var stream = new MemoryStream();
            await image.SaveAsPngAsync(stream, cancellationToken).ConfigureAwait(false);
            return stream.ToArray();
        }

        /// <summary>
        /// Captures the current viewport as a PNG file. Parent directories are created when missing.
        /// </summary>
        /// <param name="path">Destination path, typically ending in <c>.png</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task ScreenshotAsync(string path, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var png = await ScreenshotAsync(cancellationToken).ConfigureAwait(false);
            await File.WriteAllBytesAsync(path, png, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Scrolls the document to an absolute offset in CSS pixels.
        /// </summary>
        /// <param name="x">Horizontal offset.</param>
        /// <param name="y">Vertical offset.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="x"/> or <paramref name="y"/> is not finite.</exception>
        public virtual async Task ScrollToAsync(double x, double y, CancellationToken cancellationToken = default)
        {
            ThrowIfInvalidOffset(x, nameof(x));
            ThrowIfInvalidOffset(y, nameof(y));
            await RequirePage().ScrollToAsync(x, y, cancellationToken).ConfigureAwait(false);
            await PumpAsync(3, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Sets device pixels per CSS pixel (<c>window.devicePixelRatio</c>).
        /// </summary>
        /// <param name="scale">Scale factor, for example <c>2</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not finite and positive.</exception>
        public virtual async Task SetScaleAsync(double scale, CancellationToken cancellationToken = default)
        {
            if (!double.IsFinite(scale) || scale <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(scale), scale, "Scale must be finite and positive.");
            }

            await RequirePage().SetDeviceScaleAsync(scale, cancellationToken).ConfigureAwait(false);
            await PumpAsync(5, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asserts that the current URL contains <paramref name="pathFragment"/>.
        /// </summary>
        /// <param name="pathFragment">Path or URL fragment, for example <c>/other</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task ShouldBeOnAsync(string pathFragment, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pathFragment);
            for (var i = 0; i < 40; i++)
            {
                await PumpAsync(1, cancellationToken).ConfigureAwait(false);
                var state = await RequirePage().GetStateAsync(cancellationToken).ConfigureAwait(false);
                if (UrlMatches(state.Url, pathFragment))
                {
                    return;
                }
            }

            var actual = await RequirePage().GetStateAsync(cancellationToken).ConfigureAwait(false);
            await CaptureFailureAsync("should-be-on").ConfigureAwait(false);
            throw new InvalidOperationException($"Expected URL to contain '{pathFragment}'. Actual: {actual.Url}.");
        }

        /// <summary>
        /// Asserts that the current viewport PNG matches the file at <paramref name="expectedPath"/>.
        /// When the file is missing, it is written and the assertion fails so the next run can compare.
        /// </summary>
        /// <param name="expectedPath">Golden PNG path.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task ShouldMatchScreenshotAsync(string expectedPath, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(expectedPath);
            var actual = await ScreenshotAsync(cancellationToken).ConfigureAwait(false);
            if (!File.Exists(expectedPath))
            {
                var directory = Path.GetDirectoryName(expectedPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                await File.WriteAllBytesAsync(expectedPath, actual, cancellationToken).ConfigureAwait(false);
                throw new InvalidOperationException($"Wrote new golden screenshot '{expectedPath}'. Re-run the test.");
            }

            var expected = await File.ReadAllBytesAsync(expectedPath, cancellationToken).ConfigureAwait(false);
            if (!expected.AsSpan().SequenceEqual(actual))
            {
                await CaptureFailureAsync("screenshot-mismatch").ConfigureAwait(false);
                throw new InvalidOperationException($"Screenshot did not match '{expectedPath}'.");
            }
        }

        /// <summary>
        /// Asserts that <paramref name="selector"/> matches at least one node, optionally containing text.
        /// Pumps the page until the condition holds or a timeout elapses.
        /// </summary>
        /// <param name="selector">CSS selector.</param>
        /// <param name="containing">Optional text that must appear in a match.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task ShouldSeeAsync(string selector, string? containing = null, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            for (var i = 0; i < 40; i++)
            {
                await PumpAsync(1, cancellationToken).ConfigureAwait(false);
                var hits = await QueryAsync(selector, cancellationToken).ConfigureAwait(false);
                if (hits.Count > 0 && (containing is null || hits.Any(hit => hit.Text.Contains(containing, StringComparison.Ordinal))))
                {
                    return;
                }
            }

            var remaining = await QueryAsync(selector, cancellationToken).ConfigureAwait(false);
            var detail = containing is null
                ? $"Expected to find {selector}."
                : $"Expected to find {selector} containing '{containing}'.";
            await CaptureFailureAsync("should-see").ConfigureAwait(false);
            throw new InvalidOperationException($"{detail} Matches: {remaining.Count}.");
        }

        /// <summary>
        /// Returns the computed CSS value of <paramref name="property"/> on the first match of <paramref name="selector"/>.
        /// </summary>
        /// <param name="selector">CSS selector.</param>
        /// <param name="property">CSS property name, for example <c>text-decoration</c> or <c>color</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The computed value as CSS text.</returns>
        public virtual Task<string> StyleOfAsync(string selector, string property, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            ArgumentException.ThrowIfNullOrWhiteSpace(property);
            var propertyId = ParseProperty(property, nameof(property));
            return RequirePage().GetComputedStyleAsync(selector, propertyId, cancellationToken);
        }

        /// <summary>
        /// Clicks the submit control matching <paramref name="selector"/>.
        /// </summary>
        /// <param name="selector">CSS selector. Defaults to <c>button[type=submit]</c>.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual Task SubmitAsync(string selector = "button[type=submit]", CancellationToken cancellationToken = default) =>
            ClickAsync(selector, cancellationToken);

        /// <inheritdoc />
        public override async Task TestSetupAsync()
        {
            if (app is not null)
            {
                throw new InvalidOperationException("Host is already running. Call TestTearDownAsync first.");
            }

            await StartHostAsync().ConfigureAwait(false);
            await StartPageAsync().ConfigureAwait(false);
            await WaitUntilReadyAsync().ConfigureAwait(false);
        }

        /// <inheritdoc />
        public override async Task TestTearDownAsync()
        {
            await DisposePageAsync().ConfigureAwait(false);
            await StopHostAsync().ConfigureAwait(false);
            await base.TestTearDownAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Focuses <paramref name="selector"/>, types <paramref name="text"/>, and pumps the page.
        /// </summary>
        /// <param name="selector">CSS selector of a text control.</param>
        /// <param name="text">Text to type.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public virtual async Task TypeAsync(string selector, string text, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            ArgumentNullException.ThrowIfNull(text);
            OnPageActionStarting();
            var session = RequirePage();
            await session.ClickAsync(selector, cancellationToken).ConfigureAwait(false);
            await session.FocusAsync(selector, cancellationToken).ConfigureAwait(false);
            await session.TypeTextAsync(text, cancellationToken).ConfigureAwait(false);
            await AfterPageActionAsync(cancellationToken).ConfigureAwait(false);
        }

        #endregion

        #region Protected Methods

        /// <summary>
        /// Pumps the page after a click, type, or key press.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        protected virtual Task AfterPageActionAsync(CancellationToken cancellationToken) =>
            PumpAsync(5, cancellationToken);

        /// <summary>
        /// Writes a PNG of the current page next to the test host, ignoring capture failures.
        /// </summary>
        /// <param name="name">File stem under the <c>screenshots</c> directory.</param>
        /// <returns>A task that completes when the dump has been attempted.</returns>
        protected internal virtual async Task CaptureFailureAsync(string name)
        {
            if (page is null)
            {
                return;
            }

            var directory = Path.Combine(AppContext.BaseDirectory, "screenshots");
            try
            {
                var state = await GetCurrentStateAsync().ConfigureAwait(false);
                await state.SaveAsync(directory, $"{name}_{{timestamp}}").ConfigureAwait(false);
            }
            catch (Exception)
            {
                try
                {
                    await ScreenshotAsync(Path.Combine(directory, $"{name}.png")).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Last-ditch capture; the original assertion still throws.
                }
            }
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                page?.DisposeAsync().AsTask().GetAwaiter().GetResult();
                page = null;
                app?.DisposeAsync().AsTask().GetAwaiter().GetResult();
                app = null;
            }

            base.Dispose(disposing);
        }

        /// <inheritdoc />
        protected override async ValueTask DisposeAsyncCore()
        {
            await DisposePageAsync().ConfigureAwait(false);
            await StopHostAsync().ConfigureAwait(false);
            await base.DisposeAsyncCore().ConfigureAwait(false);
        }

        /// <summary>
        /// Throws when no page session is open.
        /// </summary>
        /// <exception cref="InvalidOperationException">The page has not been started.</exception>
        protected void EnsurePage() => RequirePage();

        /// <summary>
        /// Configures the running application. The default invokes <see cref="ConfigureApp"/>.
        /// </summary>
        /// <param name="application">The built application.</param>
        protected virtual void OnConfiguringApp(WebApplication application) =>
            ConfigureApp?.Invoke(application);

        /// <summary>
        /// Configures the host builder. The default invokes <see cref="ConfigureHost"/>.
        /// </summary>
        /// <param name="builder">The host builder.</param>
        protected virtual void OnConfiguringHost(WebApplicationBuilder builder) =>
            ConfigureHost?.Invoke(builder);

        /// <summary>
        /// Called after a host navigation has loaded and resource fetches have settled.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        protected virtual Task OnNavigatedAsync(CancellationToken cancellationToken) =>
            WaitUntilReadyAsync(cancellationToken);

        /// <summary>
        /// Called immediately before a host navigation.
        /// </summary>
        protected virtual void OnNavigationStarting()
        {
        }

        /// <summary>
        /// Called immediately before a click, type, or key press.
        /// </summary>
        protected virtual void OnPageActionStarting()
        {
        }

        /// <summary>
        /// Advances the page event loop and yields wall-clock time for network I/O.
        /// </summary>
        /// <param name="times">Number of pump iterations.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        protected internal async Task PumpAsync(int times, CancellationToken cancellationToken = default)
        {
            var session = RequirePage();
            for (var i = 0; i < times; i++)
            {
                await session.AdvanceAsync(null, cancellationToken).ConfigureAwait(false);
                await Task.Delay(50, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Completes after the first navigation. The default is a no-op; resource fetches already
        /// settled in <see cref="StartPageAsync"/>. Override to wait for app-specific readiness.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        protected virtual Task WaitUntilReadyAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        #endregion

        #region Private Methods

        /// <summary>
        /// Completes a click: refused page-started navigations keep the document, other errors throw,
        /// and a successful click pumps the page.
        /// </summary>
        /// <param name="result">Engine click result.</param>
        /// <param name="operation">Caller name.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        internal async Task CompleteClickAsync(Result<PageState, RenderError> result, string operation, CancellationToken cancellationToken)
        {
            if (result.IsErr && RefuseAppNavigations)
            {
                await PumpAsync(5, cancellationToken).ConfigureAwait(false);
                return;
            }

            ThrowIfNavigationFailed(result, operation);
            await AfterPageActionAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Disposes the Starling page session.
        /// </summary>
        internal async Task DisposePageAsync()
        {
            if (page is not null)
            {
                await page.DisposeAsync().ConfigureAwait(false);
                page = null;
            }
        }

        /// <summary>
        /// Walks the engine accessibility tree.
        /// </summary>
        /// <param name="node">Root node.</param>
        /// <returns>Every engine node.</returns>
        internal static IEnumerable<AccessibilityNode> FlattenEngineAccessibility(AccessibilityNode node)
        {
            yield return node;
            foreach (var child in node.Children)
            {
                foreach (var descendant in FlattenEngineAccessibility(child))
                {
                    yield return descendant;
                }
            }
        }

        /// <summary>
        /// Resolves a CSS-pixel hit point for <paramref name="selector"/>.
        /// </summary>
        /// <param name="selector">CSS selector.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Viewport coordinates at the center of the node.</returns>
        internal async Task<(double X, double Y)> HitPointAsync(string selector, CancellationToken cancellationToken)
        {
            var matches = await QueryAsync(selector, cancellationToken).ConfigureAwait(false);
            if (matches.Count == 0)
            {
                throw new InvalidOperationException($"No nodes matched '{selector}'.");
            }

            var session = RequirePage();
            var state = await session.GetStateAsync(cancellationToken).ConfigureAwait(false);
            var tree = await session.GetAccessibilityTreeAsync(cancellationToken).ConfigureAwait(false);
            var id = matches[0].Id;
            var text = matches[0].Text.Trim();
            AccessibilityNode? hit = null;
            foreach (var node in FlattenEngineAccessibility(tree))
            {
                if (!string.IsNullOrEmpty(id) && node.Element?.Id == id)
                {
                    hit = node;
                    break;
                }

                if (hit is null && text.Length > 0 && node.Name == text)
                {
                    hit = node;
                }
            }

            if (hit is null)
            {
                throw new InvalidOperationException($"Could not resolve a hit target for '{selector}'.");
            }

            return (hit.Bounds.X + (hit.Bounds.Width / 2) - state.ScrollX, hit.Bounds.Y + (hit.Bounds.Height / 2) - state.ScrollY);
        }

        /// <summary>
        /// Maps an engine accessibility node to the tester-facing type.
        /// </summary>
        /// <param name="node">Engine node.</param>
        /// <returns>The mapped node.</returns>
        internal static HeadlessAccessibilityNode MapAccessibility(AccessibilityNode node) =>
            new()
            {
                Checked = node.Checked,
                Children = [.. node.Children.Select(MapAccessibility)],
                Focused = node.Focused,
                HeadingLevel = node.HeadingLevel,
                Height = node.Bounds.Height,
                Name = node.Name,
                Role = node.Role.ToString(),
                Value = node.Value,
                Width = node.Bounds.Width,
                X = node.Bounds.X,
                Y = node.Bounds.Y
            };

        /// <summary>
        /// Parses a CSS property name such as <c>text-decoration</c> to Starling's <see cref="PropertyId"/>.
        /// </summary>
        /// <param name="cssName">CSS property name.</param>
        /// <param name="paramName">Public parameter name for exceptions.</param>
        /// <returns>The property id.</returns>
        internal static PropertyId ParseProperty(string cssName, string paramName)
        {
            var pascal = string.Concat(cssName.Split('-', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
            if (Enum.TryParse(pascal, ignoreCase: true, out PropertyId id))
            {
                return id;
            }

            throw new ArgumentException($"Unknown CSS property '{cssName}'.", paramName);
        }

        /// <summary>
        /// Resolves <paramref name="path"/> against <paramref name="appUrl"/>.
        /// A leading slash is an app path on every OS; it is not a <c>file:</c> URI.
        /// </summary>
        /// <param name="appUrl">The running host URL.</param>
        /// <param name="path">Absolute http(s) URL or path from the app root.</param>
        /// <returns>The navigation URL.</returns>
        internal static Uri ResolveUrl(Uri appUrl, string path)
        {
            if (Uri.TryCreate(path, UriKind.Absolute, out var absolute) &&
                (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
            {
                return absolute;
            }

            return new Uri(appUrl, path);
        }

        /// <summary>
        /// Returns the live page session.
        /// </summary>
        /// <returns>The page session.</returns>
        internal PageSession RequirePage()
        {
            if (page is null)
            {
                throw new InvalidOperationException($"Call {nameof(TestSetupAsync)} before driving the page.");
            }

            return page;
        }

        /// <summary>
        /// Starts Kestrel on loopback.
        /// </summary>
        internal async Task StartHostAsync()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = ApplicationName ?? GetType().Assembly.GetName().Name,
                EnvironmentName = Environments.Development
            });
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            OnConfiguringHost(builder);

            app = builder.Build();
            OnConfiguringApp(app);

            await app.StartAsync().ConfigureAwait(false);
            var url = app.Urls.First(u => u.StartsWith("http://", StringComparison.OrdinalIgnoreCase));
            AppUrl = new Uri(url.TrimEnd('/') + "/");
        }

        /// <summary>
        /// Opens a Starling page session and navigates to <see cref="AppUrl"/>.
        /// </summary>
        internal async Task StartPageAsync()
        {
            ArgumentNullException.ThrowIfNull(AppUrl);
            page = new PageSession(new RenderOptions(new ViewportSize(1024, 768), 16))
            {
                RefusePageNavigations = RefuseAppNavigations
            };
            var load = await page.NavigateAsync(AppUrl.ToString()).ConfigureAwait(false);
            if (load.IsErr)
            {
                throw new InvalidOperationException($"NavigateAsync failed: {load.Error.Message}");
            }

            await page.WaitForResourceFetchesAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Stops the Kestrel host.
        /// </summary>
        internal async Task StopHostAsync()
        {
            if (app is not null)
            {
                await app.StopAsync().ConfigureAwait(false);
                await app.DisposeAsync().ConfigureAwait(false);
                app = null;
            }

            AppUrl = null;
        }

        /// <summary>
        /// Rejects non-finite or negative click coordinates before they reach the engine.
        /// </summary>
        /// <param name="value">Coordinate.</param>
        /// <param name="paramName">Parameter name.</param>
        internal static void ThrowIfInvalidCoordinate(double value, string paramName)
        {
            if (!double.IsFinite(value) || value < 0)
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Coordinates must be finite and non-negative.");
            }
        }

        /// <summary>
        /// Rejects non-finite scroll offsets before they reach the engine.
        /// </summary>
        /// <param name="value">Offset.</param>
        /// <param name="paramName">Parameter name.</param>
        internal static void ThrowIfInvalidOffset(double value, string paramName)
        {
            if (!double.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Scroll offsets must be finite.");
            }
        }

        /// <summary>
        /// Throws when a Starling navigation result is an error.
        /// </summary>
        /// <param name="result">Navigation result.</param>
        /// <param name="operation">Caller name.</param>
        internal static void ThrowIfNavigationFailed(Result<PageState, RenderError> result, string operation)
        {
            if (result.IsErr)
            {
                throw new InvalidOperationException($"{operation} failed: {result.Error.Message}");
            }
        }

        /// <summary>
        /// Returns whether <paramref name="url"/> matches a path assertion.
        /// A fragment of <c>/</c> means the app home path, not every URL that contains a slash.
        /// </summary>
        /// <param name="url">Current document URL.</param>
        /// <param name="pathFragment">Expected path or URL fragment.</param>
        /// <returns>True when the URL matches.</returns>
        internal static bool UrlMatches(string? url, string pathFragment)
        {
            if (url is null)
            {
                return false;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return url.Contains(pathFragment, StringComparison.OrdinalIgnoreCase);
            }

            var path = uri.AbsolutePath.TrimEnd('/');
            if (pathFragment is "/" or "")
            {
                return path.Length == 0;
            }

            return path.Contains(pathFragment.Trim('/'), StringComparison.OrdinalIgnoreCase);
        }

        #endregion

    }

}
