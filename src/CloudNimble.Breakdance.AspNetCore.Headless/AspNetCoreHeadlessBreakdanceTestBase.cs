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
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// Provides a base for tests that host an ASP.NET Core app on loopback Kestrel and drive it with a headless Starling <see cref="PageSession"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class HomeTests : AspNetCoreHeadlessBreakdanceTestBase
    /// {
    ///     public HomeTests()
    ///     {
    ///         ConfigureApp = app =&gt; app.MapGet("/", () =&gt; Results.Content(html, "text/html"));
    ///     }
    ///
    ///     [TestInitialize]
    ///     public Task SetupAsync() =&gt; TestSetupAsync();
    ///
    ///     [TestCleanup]
    ///     public Task TearDownAsync() =&gt; TestTearDownAsync();
    ///
    ///     [TestMethod]
    ///     public async Task Home_ShowsHeading()
    ///     {
    ///         await ShouldSeeAsync("h1", containing: "Home");
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// Set <see cref="ConfigureApp"/>, and optionally <see cref="ConfigureHost"/>, before
    /// <see cref="TestSetupAsync"/>. Setup starts the host, navigates to it, and calls
    /// <see cref="WaitUntilReadyAsync"/>. Tests then call methods such as <see cref="TypeAsync"/> and
    /// <see cref="ClickAsync"/>; they do not manage the page session or the event loop.
    /// Blazor Interactive Server tests inherit this type and also wait for a circuit.
    /// </remarks>
    public class AspNetCoreHeadlessBreakdanceTestBase : BreakdanceTestBase
    {

        #region Fields

        private WebApplication? app;

        private PageSession? page;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the loopback URL of the running Kestrel host.
        /// </summary>
        /// <value>
        /// The base URL, ending in a slash, after <see cref="TestSetupAsync"/>; otherwise, <see langword="null"/>.
        /// </value>
        public Uri? AppUrl { get; internal set; }

        /// <summary>
        /// Gets or sets the application name used when the host is built.
        /// </summary>
        /// <value>
        /// The <see cref="WebApplicationOptions.ApplicationName"/>, or <see langword="null"/> to use the name of the test class's assembly. The default is <see langword="null"/>.
        /// </value>
        public string? ApplicationName { get; set; }

        /// <summary>
        /// Gets or sets the delegate that configures the <see cref="WebApplication"/> after it is built and before it starts.
        /// </summary>
        /// <value>
        /// A delegate that maps the app's endpoints and middleware, or <see langword="null"/> to leave the app unconfigured.
        /// </value>
        public Action<WebApplication>? ConfigureApp { get; set; }

        /// <summary>
        /// Gets or sets the delegate that configures the <see cref="WebApplicationBuilder"/> before the host is built.
        /// </summary>
        /// <value>
        /// A delegate that registers services and host settings, or <see langword="null"/> to use the defaults.
        /// </value>
        public Action<WebApplicationBuilder>? ConfigureHost { get; set; }

        /// <summary>
        /// Gets a value that indicates whether a Starling page session is open.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if a page session is open; otherwise, <see langword="false"/>.
        /// </value>
        protected internal bool HasPage => page is not null;

        /// <summary>
        /// Gets the running Kestrel application.
        /// </summary>
        /// <value>
        /// The started <see cref="WebApplication"/>, or <see langword="null"/> when the host is not running.
        /// </value>
        internal WebApplication? HostApplication => app;

        /// <summary>
        /// Gets or sets a value that indicates whether Starling refuses document navigations that the page itself starts, such as links and form posts.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to keep the current document when the page starts a navigation; otherwise, <see langword="false"/>. The default is <see langword="false"/>.
        /// </value>
        /// <remarks>
        /// Navigations from <see cref="GoToAsync"/>, <see cref="BackAsync"/>, and <see cref="ReloadAsync"/> still load.
        /// Set this before <see cref="TestSetupAsync"/>.
        /// </remarks>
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
        /// Asynchronously gets the accessibility tree of the current page.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the root node of the tree.
        /// </returns>
        public virtual async Task<HeadlessAccessibilityNode> AccessibilityTreeAsync(CancellationToken cancellationToken = default)
        {
            var tree = await RequirePage().GetAccessibilityTreeAsync(cancellationToken).ConfigureAwait(false);
            return MapAccessibility(tree);
        }

        /// <summary>
        /// Asynchronously goes back one entry in session history and waits until the page is ready again.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous navigation.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Session history is at the first entry.
        /// -or-
        /// The navigation fails.
        /// </exception>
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
        /// Asynchronously clicks a checkbox or radio button so it becomes checked.
        /// </summary>
        /// <param name="selector">The CSS selector of the checkbox or radio button.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous click.
        /// </returns>
        public virtual Task CheckAsync(string selector, CancellationToken cancellationToken = default) =>
            ClickAsync(selector, cancellationToken);

        /// <summary>
        /// Asynchronously clicks the first node that matches <paramref name="selector"/> and pumps the page.
        /// </summary>
        /// <param name="selector">The CSS selector of the node to click.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous click.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="selector"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The click fails and <see cref="RefuseAppNavigations"/> is <see langword="false"/>.
        /// </exception>
        /// <remarks>
        /// When <see cref="RefuseAppNavigations"/> is <see langword="true"/>, a navigation the click starts is refused and the current document stays.
        /// </remarks>
        public virtual async Task ClickAsync(string selector, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            OnPageActionStarting();
            var session = RequirePage();
            var result = await session.ClickAsync(selector, cancellationToken).ConfigureAwait(false);
            await CompleteClickAsync(result, nameof(ClickAsync), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously clicks at a point in the viewport and pumps the page.
        /// </summary>
        /// <param name="x">The horizontal coordinate, in CSS pixels from the left edge of the viewport.</param>
        /// <param name="y">The vertical coordinate, in CSS pixels from the top edge of the viewport.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous click.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="x"/> or <paramref name="y"/> is not finite, is negative, or falls outside the viewport.
        /// </exception>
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
        /// Asynchronously goes forward one entry in session history and waits until the page is ready again.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous navigation.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Session history is at the last entry.
        /// -or-
        /// The navigation fails.
        /// </exception>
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
        /// Asynchronously captures the page's screenshot, console log, network log, URL, title, history position, viewport, and scroll offset.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the captured state.
        /// </returns>
        public virtual async Task<BrowserState> GetCurrentStateAsync(CancellationToken cancellationToken = default)
        {
            var session = RequirePage();
            var pageState = await session.GetStateAsync(cancellationToken).ConfigureAwait(false);
            var frame = await session.GetFrameSizeAsync(cancellationToken).ConfigureAwait(false);
            var console = await session.GetConsoleAsync(cancellationToken).ConfigureAwait(false);
            var network = await ReadNetworkAsync(cancellationToken).ConfigureAwait(false);
            var png = await ScreenshotAsync(cancellationToken).ConfigureAwait(false);
            return new BrowserState
            {
                Screenshot = png,
                ConsoleLog = [.. console.Select(entry => new BrowserConsoleEntry(entry.Timestamp, entry.Level.ToString(), entry.Message))],
                NetworkLog = network,
                CanGoBack = pageState.CanGoBack,
                CanGoForward = pageState.CanGoForward,
                Url = pageState.Url,
                Title = pageState.Title,
                HistoryIndex = pageState.HistoryIndex,
                StatusCode = (HttpStatusCode?)pageState.HttpStatus,
                ViewportWidth = pageState.Viewport.Width,
                ViewportHeight = pageState.Viewport.Height,
                ScrollX = pageState.ScrollX,
                ScrollY = pageState.ScrollY,
                FrameWidth = frame.Width,
                FrameHeight = frame.Height
            };
        }

        /// <summary>
        /// Asynchronously navigates to <paramref name="path"/>, resolved against <see cref="AppUrl"/>, and waits until the page is ready.
        /// </summary>
        /// <param name="path">An absolute HTTP or HTTPS URL, or a path from the app root such as <c>/orders</c>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous navigation.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="path"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The navigation fails.
        /// </exception>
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
        /// Asynchronously moves the pointer over the first node that matches <paramref name="selector"/>, so its <c>:hover</c> styles apply.
        /// </summary>
        /// <param name="selector">The CSS selector of the node to hover over.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous pointer move.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// No node matches <paramref name="selector"/>, or the node has no hit target.
        /// </exception>
        public virtual async Task HoverAsync(string selector, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            var (x, y) = await HitPointAsync(selector, cancellationToken).ConfigureAwait(false);
            await RequirePage().MoveAsync(x, y, cancellationToken).ConfigureAwait(false);
            await PumpAsync(5, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously presses a key on the focused element and pumps the page.
        /// </summary>
        /// <param name="key">A key name such as <c>Enter</c>, <c>Tab</c>, <c>Escape</c>, or <c>Backspace</c>, or a single character.</param>
        /// <param name="shift"><see langword="true"/> to hold Shift during the key press; otherwise, <see langword="false"/>.</param>
        /// <param name="ctrl"><see langword="true"/> to hold Control during the key press; otherwise, <see langword="false"/>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous key press.
        /// </returns>
        public virtual async Task PressAsync(string key, bool shift = false, bool ctrl = false, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            OnPageActionStarting();
            await RequirePage().PressKeyAsync(key, shift, ctrl, alt: false, meta: false, cancellationToken).ConfigureAwait(false);
            await AfterPageActionAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously finds the nodes on the current page that match <paramref name="selector"/>.
        /// </summary>
        /// <param name="selector">The CSS selector to match.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the matching nodes in document order, or an empty list.
        /// </returns>
        /// <remarks>
        /// The query runs once and does not wait. To assert that content appears, use <see cref="ShouldSeeAsync"/>, which retries.
        /// </remarks>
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
        /// Asynchronously reads the console log of the current page session.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the console entries, newest last.
        /// </returns>
        protected internal async Task<IReadOnlyList<BrowserConsoleEntry>> ReadConsoleAsync(CancellationToken cancellationToken = default)
        {
            var console = await RequirePage().GetConsoleAsync(cancellationToken).ConfigureAwait(false);
            return [.. console.Select(entry => new BrowserConsoleEntry(entry.Timestamp, entry.Level.ToString(), entry.Message))];
        }

        /// <summary>
        /// Asynchronously reads the network log of the current page session.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the requests the session observed, oldest first.
        /// </returns>
        /// <remarks>
        /// <see cref="GetCurrentStateAsync"/> returns the same entries with a screenshot and the console log. Use this method to
        /// poll the network log, because it paints nothing.
        /// </remarks>
        protected internal async Task<IReadOnlyList<BrowserNetworkEntry>> ReadNetworkAsync(CancellationToken cancellationToken = default)
        {
            var network = await RequirePage().GetNetworkAsync(cancellationToken).ConfigureAwait(false);
            return [.. network.Select(entry => new BrowserNetworkEntry(entry.Url, entry.Method, (HttpStatusCode?)entry.StatusCode, entry.Duration, entry.Error))];
        }

        /// <summary>
        /// Asynchronously reloads the current document and waits until the page is ready.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous reload.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The reload fails.
        /// </exception>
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
        /// Asynchronously resizes the viewport and pumps the page.
        /// </summary>
        /// <param name="width">The viewport width, in CSS pixels. It must be greater than zero.</param>
        /// <param name="height">The viewport height, in CSS pixels. It must be greater than zero.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous resize.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="width"/> or <paramref name="height"/> is zero or negative.
        /// </exception>
        public virtual async Task ResizeAsync(int width, int height, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
            await RequirePage().ResizeAsync(new ViewportSize(width, height), cancellationToken).ConfigureAwait(false);
            await PumpAsync(5, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously captures the page state with <see cref="GetCurrentStateAsync"/> and writes its screenshot, console, and network files.
        /// </summary>
        /// <param name="directory">The folder to write to, or <see langword="null"/> for a <c>browser-state</c> folder under the test host's base directory.</param>
        /// <param name="pattern">The file name stem, which may contain the <c>{object}</c> and <c>{timestamp}</c> tokens, or <see langword="null"/> for the default stem.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the paths of the files written.
        /// </returns>
        public virtual async Task<IReadOnlyList<string>> SaveCurrentStateAsync(string? directory = null, string? pattern = null, CancellationToken cancellationToken = default)
        {
            var state = await GetCurrentStateAsync(cancellationToken).ConfigureAwait(false);
            return await state.SaveAsync(directory, pattern, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously captures the current viewport as a PNG image.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the PNG-encoded bytes.
        /// </returns>
        public virtual async Task<byte[]> ScreenshotAsync(CancellationToken cancellationToken = default)
        {
            using var frame = await RequirePage().RenderAsync(cancellationToken).ConfigureAwait(false);
            using var image = Image.LoadPixelData<Rgba32>(frame.Rgba, frame.Width, frame.Height);
            using var stream = new MemoryStream();
            await image.SaveAsPngAsync(stream, cancellationToken).ConfigureAwait(false);
            return stream.ToArray();
        }

        /// <summary>
        /// Asynchronously captures the current viewport and writes it to a PNG file, creating missing parent folders.
        /// </summary>
        /// <param name="path">The path of the file to write, typically ending in <c>.png</c>. An existing file is overwritten.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous capture and write.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="path"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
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
        /// Asynchronously scrolls the document to an absolute offset and pumps the page.
        /// </summary>
        /// <param name="x">The horizontal scroll offset, in CSS pixels.</param>
        /// <param name="y">The vertical scroll offset, in CSS pixels.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous scroll.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="x"/> or <paramref name="y"/> is not finite.
        /// </exception>
        public virtual async Task ScrollToAsync(double x, double y, CancellationToken cancellationToken = default)
        {
            ThrowIfInvalidOffset(x, nameof(x));
            ThrowIfInvalidOffset(y, nameof(y));
            await RequirePage().ScrollToAsync(x, y, cancellationToken).ConfigureAwait(false);
            await PumpAsync(3, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously sets the number of device pixels per CSS pixel, which the page sees as <c>window.devicePixelRatio</c>.
        /// </summary>
        /// <param name="scale">The scale factor, for example <c>2</c>. It must be finite and greater than zero.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous change.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="scale"/> is not finite, or is zero or negative.
        /// </exception>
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
        /// Asynchronously asserts that the current URL contains <paramref name="pathFragment"/>, pumping the page until it does or the retries run out.
        /// </summary>
        /// <param name="pathFragment">The path or URL fragment to look for, for example <c>/other</c>. A value of <c>/</c> matches only the app's home path.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous assertion.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The URL does not contain <paramref name="pathFragment"/> after about 40 pumps. A failure screenshot is saved first.
        /// </exception>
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
        /// Asynchronously asserts that a PNG of the current viewport matches the golden file at <paramref name="expectedPath"/> byte for byte.
        /// </summary>
        /// <param name="expectedPath">The path of the golden PNG file.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous assertion.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The golden file did not exist and was written.
        /// -or-
        /// The screenshot does not match the golden file. A failure screenshot is saved first.
        /// </exception>
        /// <remarks>
        /// When the golden file is missing, the method writes it and fails, so the next run has something to compare against.
        /// </remarks>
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
        /// Asynchronously asserts that <paramref name="selector"/> matches at least one node, pumping the page until it does or the retries run out.
        /// </summary>
        /// <param name="selector">The CSS selector to match.</param>
        /// <param name="containing">Text that a matching node must contain, compared ordinally, or <see langword="null"/> to accept any match.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous assertion.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// No matching node, or none containing <paramref name="containing"/>, appears after about 40 pumps. A failure screenshot is saved first.
        /// </exception>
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
        /// Asynchronously gets the computed value of a CSS property on the first node that matches <paramref name="selector"/>.
        /// </summary>
        /// <param name="selector">The CSS selector of the node.</param>
        /// <param name="property">The CSS property name, for example <c>text-decoration</c> or <c>color</c>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the computed value as CSS text.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="selector"/> or <paramref name="property"/> is <see langword="null"/>, empty, or white space.
        /// -or-
        /// <paramref name="property"/> is not a known CSS property.
        /// </exception>
        public virtual Task<string> StyleOfAsync(string selector, string property, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selector);
            ArgumentException.ThrowIfNullOrWhiteSpace(property);
            var propertyId = ParseProperty(property, nameof(property));
            return RequirePage().GetComputedStyleAsync(selector, propertyId, cancellationToken);
        }

        /// <summary>
        /// Asynchronously clicks the submit control that matches <paramref name="selector"/>.
        /// </summary>
        /// <param name="selector">The CSS selector of the submit control. The default is <c>button[type=submit]</c>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous click.
        /// </returns>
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
        /// Asynchronously clicks and focuses the control that matches <paramref name="selector"/>, types <paramref name="text"/>, and pumps the page.
        /// </summary>
        /// <param name="selector">The CSS selector of a text control.</param>
        /// <param name="text">The text to type. It may be empty.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous typing.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="selector"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="text"/> is <see langword="null"/>.
        /// </exception>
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
        /// Asynchronously settles the page after a click, typing, or key press. The default pumps the page five times.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous wait.
        /// </returns>
        protected virtual Task AfterPageActionAsync(CancellationToken cancellationToken) =>
            PumpAsync(5, cancellationToken);

        /// <summary>
        /// Asynchronously saves the current page state to the <c>screenshots</c> folder under the test host's base directory, ignoring capture failures.
        /// </summary>
        /// <param name="name">The file name stem for the saved files.</param>
        /// <returns>
        /// A task that completes when the capture has been attempted.
        /// </returns>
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
        /// Throws an exception when no page session is open.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The page session has not been started.
        /// </exception>
        protected void EnsurePage() => RequirePage();

        /// <summary>
        /// Configures the built application before it starts. The default invokes <see cref="ConfigureApp"/>.
        /// </summary>
        /// <param name="application">The built application.</param>
        protected virtual void OnConfiguringApp(WebApplication application) =>
            ConfigureApp?.Invoke(application);

        /// <summary>
        /// Configures the host builder before the host is built. The default invokes <see cref="ConfigureHost"/>.
        /// </summary>
        /// <param name="builder">The host builder.</param>
        protected virtual void OnConfiguringHost(WebApplicationBuilder builder) =>
            ConfigureHost?.Invoke(builder);

        /// <summary>
        /// Asynchronously runs after a host navigation has loaded and its resource fetches have settled. The default calls <see cref="WaitUntilReadyAsync"/>.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous wait.
        /// </returns>
        protected virtual Task OnNavigatedAsync(CancellationToken cancellationToken) =>
            WaitUntilReadyAsync(cancellationToken);

        /// <summary>
        /// Runs immediately before a host navigation. The default does nothing.
        /// </summary>
        protected virtual void OnNavigationStarting()
        {
        }

        /// <summary>
        /// Runs immediately before a click, typing, or key press. The default does nothing.
        /// </summary>
        protected virtual void OnPageActionStarting()
        {
        }

        /// <summary>
        /// Asynchronously advances the page event loop, waiting 50 milliseconds after each step so network I/O can complete.
        /// </summary>
        /// <param name="times">The number of event loop steps to run.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous pumping.
        /// </returns>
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
        /// Asynchronously waits until the app is ready after a navigation. The default completes immediately.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the app is ready.
        /// </returns>
        /// <remarks>
        /// Resource fetches have already settled in <see cref="StartPageAsync"/> when this runs. Override it to wait for app-specific readiness, such as a Blazor circuit.
        /// </remarks>
        protected virtual Task WaitUntilReadyAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        #endregion

        #region Private Methods

        /// <summary>
        /// Asynchronously finishes a click: a refused page navigation keeps the document, other errors throw, and a successful click pumps the page.
        /// </summary>
        /// <param name="result">The result of the engine's click.</param>
        /// <param name="operation">The name of the calling method, used in the exception message.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous completion.
        /// </returns>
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
        /// Asynchronously disposes the Starling page session, if one is open.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous dispose.
        /// </returns>
        internal async Task DisposePageAsync()
        {
            if (page is not null)
            {
                await page.DisposeAsync().ConfigureAwait(false);
                page = null;
            }
        }

        /// <summary>
        /// Walks an engine accessibility tree depth first.
        /// </summary>
        /// <param name="node">The root node of the tree.</param>
        /// <returns>
        /// The root node followed by every descendant.
        /// </returns>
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
        /// Asynchronously finds the viewport point, in CSS pixels, at the center of the first node that matches <paramref name="selector"/>.
        /// </summary>
        /// <param name="selector">The CSS selector of the node.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the viewport coordinates of the node's center.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// No node matches <paramref name="selector"/>.
        /// -or-
        /// The node has no matching accessibility node to take bounds from.
        /// </exception>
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
        /// Converts an engine accessibility node, and its descendants, to a <see cref="HeadlessAccessibilityNode"/>.
        /// </summary>
        /// <param name="node">The engine node to convert.</param>
        /// <returns>
        /// The converted node.
        /// </returns>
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
        /// Converts a CSS property name such as <c>text-decoration</c> to a Starling <see cref="PropertyId"/>.
        /// </summary>
        /// <param name="cssName">The CSS property name, in kebab case.</param>
        /// <param name="paramName">The name of the public parameter to report in the exception.</param>
        /// <returns>
        /// The matching property identifier.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="cssName"/> is not a known CSS property.
        /// </exception>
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
        /// </summary>
        /// <param name="appUrl">The base URL of the running host.</param>
        /// <param name="path">An absolute HTTP or HTTPS URL, or a path from the app root.</param>
        /// <returns>
        /// <paramref name="path"/> itself when it is an absolute HTTP or HTTPS URL; otherwise, <paramref name="path"/> resolved against <paramref name="appUrl"/>.
        /// </returns>
        /// <remarks>
        /// A leading slash is an app path on every OS, never a <c>file:</c> URI.
        /// </remarks>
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
        /// Gets the open page session, or throws an exception when there is none.
        /// </summary>
        /// <returns>
        /// The open page session.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync"/> has not been called.
        /// </exception>
        internal PageSession RequirePage()
        {
            if (page is null)
            {
                throw new InvalidOperationException($"Call {nameof(TestSetupAsync)} before driving the page.");
            }

            return page;
        }

        /// <summary>
        /// Asynchronously builds the host, starts Kestrel on a free loopback port, and sets <see cref="AppUrl"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous start.
        /// </returns>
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
        /// Asynchronously opens a 1024 by 768 Starling page session, navigates to <see cref="AppUrl"/>, and waits for resource fetches to settle.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous start.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The first navigation fails, or the app answers it with an HTTP error status.
        /// </exception>
        /// <remarks>
        /// Starling renders an error response like any other page, as a browser does. A start page that answers 404 or 500
        /// almost always means the host maps nothing there, so setup fails with the status and the tests don't run against
        /// an error page.
        /// </remarks>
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

            if (load.Value.HttpStatus is >= 400 and var status)
            {
                throw new InvalidOperationException($"NavigateAsync failed: {AppUrl} answered HTTP {status}. Map the start page in ConfigureApp.");
            }

            await page.WaitForResourceFetchesAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously stops and disposes the Kestrel host, if it is running, and clears <see cref="AppUrl"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous stop.
        /// </returns>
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
        /// Throws an exception when a click coordinate is not finite or is negative, before it reaches the engine.
        /// </summary>
        /// <param name="value">The coordinate to check, in CSS pixels.</param>
        /// <param name="paramName">The name of the parameter to report in the exception.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="value"/> is not finite or is negative.
        /// </exception>
        internal static void ThrowIfInvalidCoordinate(double value, string paramName)
        {
            if (!double.IsFinite(value) || value < 0)
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Coordinates must be finite and non-negative.");
            }
        }

        /// <summary>
        /// Throws an exception when a scroll offset is not finite, before it reaches the engine.
        /// </summary>
        /// <param name="value">The offset to check, in CSS pixels.</param>
        /// <param name="paramName">The name of the parameter to report in the exception.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="value"/> is not finite.
        /// </exception>
        internal static void ThrowIfInvalidOffset(double value, string paramName)
        {
            if (!double.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Scroll offsets must be finite.");
            }
        }

        /// <summary>
        /// Throws an exception when a Starling navigation result is an error.
        /// </summary>
        /// <param name="result">The result of the navigation.</param>
        /// <param name="operation">The name of the calling method, used in the exception message.</param>
        /// <exception cref="InvalidOperationException">
        /// <paramref name="result"/> is an error.
        /// </exception>
        internal static void ThrowIfNavigationFailed(Result<PageState, RenderError> result, string operation)
        {
            if (result.IsErr)
            {
                throw new InvalidOperationException($"{operation} failed: {result.Error.Message}");
            }
        }

        /// <summary>
        /// Determines whether <paramref name="url"/> satisfies a path assertion.
        /// </summary>
        /// <param name="url">The URL of the current document, or <see langword="null"/>.</param>
        /// <param name="pathFragment">The expected path or URL fragment. A value of <c>/</c> or an empty string means the app's home path.</param>
        /// <returns>
        /// <see langword="true"/> if the path of <paramref name="url"/> contains <paramref name="pathFragment"/>, compared case-insensitively; otherwise, <see langword="false"/>.
        /// </returns>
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
