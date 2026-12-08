using CloudNimble.Breakdance.AspNetCore.Headless;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Provides a base for tests that host a Blazor Web App on loopback Kestrel and drive it with a headless Starling browser.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class TypeaheadTests : BlazorHeadlessBreakdanceTestBase&lt;App&gt;
    /// {
    ///     public TypeaheadTests()
    ///     {
    ///         UseClientAssembly&lt;Client._Imports&gt;(InteractiveMode.Auto);
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// Call <see cref="UseRootComponent{TRoot}"/>, or inherit <see cref="BlazorHeadlessBreakdanceTestBase{TRoot}"/>, before setup.
    /// For WebAssembly or Auto, also call <see cref="UseClientAssembly{TClient}"/>.
    /// Setup starts the host, navigates to it, and waits until the selected runtime is interactive.
    /// </remarks>
    public class BlazorHeadlessBreakdanceTestBase : AspNetCoreHeadlessBreakdanceTestBase
    {

        #region Fields

        /// <summary>
        /// Whether the current <see cref="InteractiveMode.Auto"/> page runs on a Server circuit, not on WebAssembly.
        /// </summary>
        private bool autoPageUsesCircuit;

        private Type? clientAssemblyMarker;

        /// <summary>
        /// The ids of the documents that had reported a state when the last navigation began.
        /// </summary>
        private readonly HashSet<string> earlierDocumentIds = new(StringComparer.Ordinal);

        /// <summary>
        /// The path segment Blazor serves its runtime and the app's assemblies under.
        /// </summary>
        private const string FrameworkPath = "/_framework/";

        private int navigationOpened;

        private int pageActionInbound;

        private int pageActionOpened;

        private Type? rootComponentType;

        /// <summary>
        /// Whether Blazor has recorded, in the page's <c>localStorage</c>, that every WebAssembly resource is downloaded.
        /// </summary>
        private bool webAssemblyResourcesCached;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the fluent assertions for circuit openings and inbound hub activity.
        /// </summary>
        /// <value>
        /// The assertions over <see cref="CircuitProbe"/>.
        /// </value>
        /// <remarks>
        /// They apply to <see cref="InteractiveMode.Server"/> and to the first, uncached visit in <see cref="InteractiveMode.Auto"/>.
        /// </remarks>
        public CircuitAssertions Circuit { get; }

        /// <summary>
        /// Gets or sets the maximum number of pumps to wait for a circuit.
        /// </summary>
        /// <value>
        /// The maximum number of pumps. The default is 120.
        /// </value>
        internal int CircuitReadyMaxPumps { get; set; } = 120;

        /// <summary>
        /// Gets or sets the number of inbound hub activities required, after the first navigation, before a circuit counts as ready.
        /// </summary>
        /// <value>
        /// The minimum number of inbound activities. The default is 4.
        /// </value>
        internal int CircuitReadyMinimumInbound { get; set; } = 4;

        /// <summary>
        /// Gets or sets the number of pumps to wait after a circuit opens, so its <c>setListener</c> batches can apply.
        /// </summary>
        /// <value>
        /// The number of pumps. The default is 20.
        /// </value>
        internal int CircuitSettlePumps { get; set; } = 20;

        /// <summary>
        /// Gets the raw circuit counters.
        /// </summary>
        /// <value>
        /// The probe that the host's circuit handler records on.
        /// </value>
        /// <remarks>
        /// For assertions, prefer <see cref="Circuit"/>.
        /// </remarks>
        public CircuitProbe CircuitProbe { get; } = new();

        /// <summary>
        /// Gets the options the root <c>App</c> component reads to choose its <c>@rendermode</c>.
        /// </summary>
        /// <value>
        /// The options, registered as a singleton on the host.
        /// </value>
        public BlazorHeadlessOptions HeadlessOptions { get; } = new();

        /// <summary>
        /// Gets or sets the interactive runtime the document uses.
        /// </summary>
        /// <value>
        /// One of the enumeration values that specifies the runtime. The default is <see cref="InteractiveMode.Server"/>.
        /// </value>
        /// <remarks>
        /// Prefer <see cref="UseClientAssembly{TClient}"/> to setting this directly.
        /// </remarks>
        public InteractiveMode Mode
        {
            get => HeadlessOptions.Mode;
            set => HeadlessOptions.Mode = value;
        }

        /// <summary>
        /// Gets the Razor Components root mapped on the Kestrel host.
        /// </summary>
        /// <value>
        /// The root component type, or <see langword="null"/> until <see cref="UseRootComponent{TRoot}"/> is called.
        /// </value>
        internal Type? RootComponentType => rootComponentType;

        /// <summary>
        /// Gets or sets the maximum number of pumps to wait for Blazor to record the WebAssembly files that Auto downloads in the background.
        /// </summary>
        /// <value>
        /// The maximum number of pumps. The default is 2400.
        /// </value>
        /// <remarks>
        /// The download of about 200 files took from under 1 second to about 54 seconds (roughly 900 pumps) after setup in
        /// measured runs, so the limit leaves room for a slow run.
        /// </remarks>
        internal int WasmDownloadMaxPumps { get; set; } = 2400;

        /// <summary>
        /// Gets or sets the number of pumps between two looks at the console while the WebAssembly files download.
        /// </summary>
        /// <value>
        /// The number of pumps. The default is 10.
        /// </value>
        internal int WasmDownloadPumpsPerLook { get; set; } = 10;

        /// <summary>
        /// Gets or sets the maximum number of pumps to wait for WebAssembly to become interactive.
        /// </summary>
        /// <value>
        /// The maximum number of pumps. The default is 240.
        /// </value>
        internal int WasmReadyMaxPumps { get; set; } = 240;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BlazorHeadlessBreakdanceTestBase"/> class with <see cref="Mode"/> set to <see cref="InteractiveMode.Server"/>.
        /// </summary>
        public BlazorHeadlessBreakdanceTestBase()
        {
            Circuit = new CircuitAssertions(CircuitProbe);
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override async Task BackAsync(CancellationToken cancellationToken = default)
        {
            await RememberDocumentsAsync(cancellationToken).ConfigureAwait(false);
            await base.BackAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public override async Task ForwardAsync(CancellationToken cancellationToken = default)
        {
            await RememberDocumentsAsync(cancellationToken).ConfigureAwait(false);
            await base.ForwardAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public override async Task GoToAsync(string path, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            await RememberDocumentsAsync(cancellationToken).ConfigureAwait(false);
            await base.GoToAsync(path, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public override async Task ReloadAsync(CancellationToken cancellationToken = default)
        {
            await RememberDocumentsAsync(cancellationToken).ConfigureAwait(false);
            await base.ReloadAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public override async Task TypeAsync(string selector, string text, CancellationToken cancellationToken = default)
        {
            var inbound = CircuitProbe.InboundActivities;
            await base.TypeAsync(selector, text, cancellationToken).ConfigureAwait(false);
            if (UsesCircuitEvents)
            {
                Circuit.ShouldHaveHandledEvents(inbound);
            }
        }

        /// <summary>
        /// Registers the Blazor client assembly and selects the interactive runtime.
        /// </summary>
        /// <typeparam name="TClient">A public type from the client assembly, typically <c>_Imports</c>.</typeparam>
        /// <param name="mode">One of the enumeration values that specifies the runtime to enable.</param>
        /// <remarks>
        /// Required for <see cref="InteractiveMode.WebAssembly"/> and <see cref="InteractiveMode.Auto"/>. For <see cref="InteractiveMode.Server"/>,
        /// call it only when pages live in the client project. Call it before setup.
        /// </remarks>
        public void UseClientAssembly<TClient>(InteractiveMode mode)
            where TClient : class
        {
            clientAssemblyMarker = typeof(TClient);
            Mode = mode;
        }

        /// <summary>
        /// Sets the Razor Components root, the HTML shell, that the Kestrel host maps, and names the host application after its assembly.
        /// </summary>
        /// <typeparam name="TRoot">The root component, typically <c>App</c>.</typeparam>
        public void UseRootComponent<TRoot>()
            where TRoot : IComponent
        {
            rootComponentType = typeof(TRoot);
            ApplicationName = typeof(TRoot).Assembly.GetName().Name;
        }

        /// <summary>
        /// Asynchronously waits until the page can run on WebAssembly: the runtime is interactive, or, on an
        /// <see cref="InteractiveMode.Auto"/> page that runs on a Server circuit, the WebAssembly files it downloads in the
        /// background have all arrived.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the next visit can run on WebAssembly.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="Mode"/> is <see cref="InteractiveMode.Server"/>, which never loads WebAssembly.
        /// -or-
        /// A WebAssembly file fails to download.
        /// -or-
        /// The download does not finish within the pump limit.
        /// </exception>
        /// <example>
        /// Test the warm visit of an Auto app, the one a returning user gets:
        /// <code>
        /// [TestMethod]
        /// public async Task WarmVisit_RunsOnWebAssembly()
        /// {
        ///     Circuit.ShouldHaveOpened();
        ///
        ///     await WaitForWebAssemblyReadyAsync();
        ///     await ReloadAsync();
        ///
        ///     await TypeAsync("input[role='combobox']", "ap");
        ///     await ShouldSeeAsync("[data-option='Apple']");
        /// }
        /// </code>
        /// </example>
        /// <remarks>
        /// Auto runs a cold visit on a Server circuit and downloads the app's assemblies in the background. A later
        /// <c>ReloadAsync</c> or <c>GoToAsync</c> runs on WebAssembly only when that download has finished; before then it opens
        /// another Server circuit, as it does in a browser. Call this method between the two visits when the test needs the
        /// second one on WebAssembly. On a page that already runs on WebAssembly it returns once the runtime is interactive.
        /// <para>
        /// The wait is exact. Blazor records the finished download in the page's <c>localStorage</c>, and the JS initializer
        /// that Breakdance adds to the hosted app reports that record on the console, where this method reads it.
        /// </para>
        /// </remarks>
        public async Task WaitForWebAssemblyReadyAsync(CancellationToken cancellationToken = default)
        {
            if (Mode is InteractiveMode.Server)
            {
                throw new InvalidOperationException(
                    $"{nameof(InteractiveMode)}.{nameof(InteractiveMode.Server)} never loads WebAssembly. " +
                    $"Call {nameof(UseClientAssembly)} with {nameof(InteractiveMode.Auto)} or {nameof(InteractiveMode.WebAssembly)} in the constructor.");
            }

            EnsurePage();
            if (!UsesCircuitEvents)
            {
                await WaitForWebAssemblyAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            await WaitForWebAssemblyDownloadAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously pumps the page until the selected runtime has attached its document event listeners.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the page is interactive.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The runtime does not become interactive within the pump limit.
        /// </exception>
        public Task WaitUntilInteractiveAsync(CancellationToken cancellationToken = default) =>
            WaitUntilReadyAsync(cancellationToken);

        #endregion

        #region Protected Methods

        /// <inheritdoc />
        protected override async Task AfterPageActionAsync(CancellationToken cancellationToken)
        {
            await PumpAsync(20, cancellationToken).ConfigureAwait(false);
            if (!UsesCircuitEvents)
            {
                return;
            }

            if (CircuitProbe.OpenedIds.Count > pageActionOpened)
            {
                await WaitForCircuitAsync(pageActionOpened, cancellationToken).ConfigureAwait(false);
                return;
            }

            if (CircuitProbe.InboundActivities > pageActionInbound)
            {
                Circuit.ShouldHaveHandledEvents(pageActionInbound);
            }
        }

        /// <inheritdoc />
        protected override void OnConfiguringApp(WebApplication application)
        {
            ArgumentNullException.ThrowIfNull(rootComponentType);

            // Before anything reads the web root: Blazor takes its JS initializers from a manifest there.
            application.Environment.WebRootFileProvider = new HeadlessInitializerFileProvider(
                application.Environment.WebRootFileProvider, application.Environment.ApplicationName, watchDownload: NeedsWasm);
            application.Use(HeadlessInitializer.ServeScriptAsync);
            application.UseAntiforgery();
            application.MapStaticAssets();
            typeof(BlazorHeadlessBreakdanceTestBase)
                .GetMethod(nameof(MapRoot), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .MakeGenericMethod(rootComponentType)
                .Invoke(this, [application]);
            base.OnConfiguringApp(application);
        }

        /// <inheritdoc />
        protected override void OnConfiguringHost(WebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(rootComponentType);
            if ((Mode is InteractiveMode.WebAssembly or InteractiveMode.Auto) && clientAssemblyMarker is null)
            {
                throw new InvalidOperationException(
                    $"{nameof(UseClientAssembly)} is required when {nameof(Mode)} is {Mode}.");
            }

            // A new host is a new origin and a new page session, so nothing learned from the last one holds. Some test
            // frameworks run every test of a class on one instance.
            autoPageUsesCircuit = false;
            earlierDocumentIds.Clear();
            webAssemblyResourcesCached = false;

            builder.WebHost.UseStaticWebAssets();
            builder.Services.AddSingleton(HeadlessOptions);
            builder.Services.AddSingleton(CircuitProbe);
            var razor = builder.Services.AddRazorComponents();
            if (NeedsServer)
            {
                razor.AddInteractiveServerComponents(options => options.DetailedErrors = true);
                builder.Services.AddScoped<CircuitHandler, TrackingCircuitHandler>();
            }

            if (NeedsWasm)
            {
                razor.AddInteractiveWebAssemblyComponents();
            }

            base.OnConfiguringHost(builder);
        }

        /// <inheritdoc />
        protected override Task OnNavigatedAsync(CancellationToken cancellationToken) =>
            WaitUntilReadyAfterNavigationAsync(cancellationToken);

        /// <inheritdoc />
        protected override void OnNavigationStarting() =>
            navigationOpened = CircuitProbe.OpenedIds.Count;

        /// <inheritdoc />
        protected override void OnPageActionStarting()
        {
            pageActionOpened = CircuitProbe.OpenedIds.Count;
            pageActionInbound = CircuitProbe.InboundActivities;
        }

        /// <inheritdoc />
        protected override Task WaitUntilReadyAsync(CancellationToken cancellationToken = default) =>
            Mode switch
            {
                InteractiveMode.WebAssembly => WaitForWebAssemblyAsync(cancellationToken),
                InteractiveMode.Auto => WaitForAutoAsync(navigationOpened, cancellationToken),
                _ => WaitForCircuitAsync(previousOpened: 0, cancellationToken)
            };

        #endregion

        #region Private Methods

        /// <summary>
        /// Gets a value that indicates whether <see cref="Mode"/> needs Interactive Server services.
        /// </summary>
        /// <value>
        /// <see langword="true"/> for <see cref="InteractiveMode.Server"/> and <see cref="InteractiveMode.Auto"/>; otherwise, <see langword="false"/>.
        /// </value>
        private bool NeedsServer => Mode is InteractiveMode.Server or InteractiveMode.Auto;

        /// <summary>
        /// Gets a value that indicates whether <see cref="Mode"/> needs Interactive WebAssembly services.
        /// </summary>
        /// <value>
        /// <see langword="true"/> for <see cref="InteractiveMode.WebAssembly"/> and <see cref="InteractiveMode.Auto"/>; otherwise, <see langword="false"/>.
        /// </value>
        private bool NeedsWasm => Mode is InteractiveMode.WebAssembly or InteractiveMode.Auto;

        /// <summary>
        /// Gets a value that indicates whether page actions travel over a circuit, so inbound activity assertions apply.
        /// </summary>
        /// <value>
        /// <see langword="true"/> for <see cref="InteractiveMode.Server"/>, or for <see cref="InteractiveMode.Auto"/> while the current page runs on a circuit; otherwise, <see langword="false"/>.
        /// </value>
        private bool UsesCircuitEvents =>
            Mode is InteractiveMode.Server
            || (Mode is InteractiveMode.Auto && autoPageUsesCircuit);

        /// <summary>
        /// Asynchronously describes the states Breakdance's JS initializer has written, for a failure message.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the states of the current document, such as <c>web-started, server-started</c>, or <c>none</c>.
        /// </returns>
        internal async Task<string> DescribeInitializerStatesAsync(CancellationToken cancellationToken = default)
        {
            var states = await ReadCurrentDocumentStatesAsync(cancellationToken).ConfigureAwait(false);
            return states.Count == 0 ? "none" : string.Join(", ", states);
        }

        /// <summary>
        /// Asynchronously determines whether the WebAssembly runtime has started on the current document.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces <see langword="true"/> if Breakdance's JS initializer has written
        /// <c>webassembly-started</c> for a document loaded since the last navigation began; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Blazor calls the initializer's <c>afterWebAssemblyStarted</c> once the runtime runs in the page, so the app does not
        /// have to render anything for Breakdance to find.
        /// </remarks>
        internal async Task<bool> IsWebAssemblyInteractiveAsync(CancellationToken cancellationToken = default)
        {
            var states = await ReadCurrentDocumentStatesAsync(cancellationToken).ConfigureAwait(false);
            return states.Contains(HeadlessInitializer.WebAssemblyStarted, StringComparer.Ordinal);
        }

        /// <summary>
        /// Asynchronously reads the states the current document has written.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the states of the newest document in the console, oldest first. The list is
        /// empty while the page a navigation asked for has not reported yet.
        /// </returns>
        /// <remarks>
        /// The newest document is the one that wrote the last <c>web-started</c> line, so a page loaded by a click (a form
        /// post, a link that is not enhanced) replaces the one before it without Breakdance being told. A document noted by
        /// <see cref="RememberDocumentsAsync"/> is the page being left, and never counts.
        /// </remarks>
        internal async Task<IReadOnlyList<string>> ReadCurrentDocumentStatesAsync(CancellationToken cancellationToken = default)
        {
            var states = await ReadInitializerStatesAsync(cancellationToken).ConfigureAwait(false);
            if (states.Count == 0)
            {
                return [];
            }

            var started = states.LastOrDefault(state => state.State == HeadlessInitializer.WebStarted);
            var current = started.DocumentId ?? states[^1].DocumentId;
            return earlierDocumentIds.Contains(current)
                ? []
                : [.. states.Where(state => state.DocumentId == current).Select(state => state.State)];
        }

        /// <summary>
        /// Maps <typeparamref name="TRoot"/> with the render modes that <see cref="Mode"/> needs, plus the client assembly when one is registered.
        /// </summary>
        /// <typeparam name="TRoot">The root component to map.</typeparam>
        /// <param name="application">The application to map the component on.</param>
        internal void MapRoot<TRoot>(WebApplication application)
            where TRoot : IComponent
        {
            var endpoints = application.MapRazorComponents<TRoot>();
            if (NeedsServer)
            {
                endpoints.AddInteractiveServerRenderMode();
            }

            if (NeedsWasm)
            {
                endpoints.AddInteractiveWebAssemblyRenderMode();
            }

            if (clientAssemblyMarker is not null)
            {
                endpoints.AddAdditionalAssemblies(clientAssemblyMarker.Assembly);
            }
        }

        /// <summary>
        /// Asynchronously reads the states Breakdance's JS initializer has written to the console, and remembers whether Blazor
        /// has recorded the WebAssembly download.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the states still in the console, oldest first, each with its document id.
        /// </returns>
        /// <remarks>
        /// Starling keeps only the latest console entries, so a state can drop out of the log on a page that logs a lot. The
        /// download record is kept in a field once seen, because it is asked for long after it was written.
        /// </remarks>
        internal async Task<IReadOnlyList<(string State, string DocumentId)>> ReadInitializerStatesAsync(CancellationToken cancellationToken = default)
        {
            var states = HeadlessInitializer.ReadStates(await ReadConsoleAsync(cancellationToken).ConfigureAwait(false));
            webAssemblyResourcesCached |= states.Any(state => state.State == HeadlessInitializer.WebAssemblyResourcesCached);
            return states;
        }

        /// <summary>
        /// Asynchronously reads the text of the page's first <c>[data-renderer]</c> probe element.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the probe text, or an empty string if the page has no probe.
        /// </returns>
        internal async Task<string> ReadRendererAsync(CancellationToken cancellationToken = default)
        {
            var hits = await QueryAsync("[data-renderer]", cancellationToken).ConfigureAwait(false);
            return hits.Count == 0 ? string.Empty : hits[0].Text;
        }

        /// <summary>
        /// Asynchronously notes every document that has reported a state so far, so states written after the coming navigation
        /// can be told from theirs.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous read.
        /// </returns>
        /// <remarks>
        /// The console keeps the lines of earlier documents after a navigation. Without this, a reload of a WebAssembly page
        /// would look ready at once, on the strength of the line the page before it wrote.
        /// </remarks>
        internal async Task RememberDocumentsAsync(CancellationToken cancellationToken = default)
        {
            EnsurePage();
            foreach (var state in await ReadInitializerStatesAsync(cancellationToken).ConfigureAwait(false))
            {
                earlierDocumentIds.Add(state.DocumentId);
            }
        }

        /// <summary>
        /// Asynchronously waits until an <see cref="InteractiveMode.Auto"/> page is ready: the page has opened a circuit of its own, or it reports interactive WebAssembly.
        /// </summary>
        /// <param name="previousOpened">The number of circuits that had opened before the navigation that loaded the page.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the page is interactive.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The page does not become interactive within <see cref="WasmReadyMaxPumps"/> pumps.
        /// </exception>
        /// <remarks>
        /// Auto runs a cold visit on a Server circuit and a later visit on WebAssembly, once the runtime is downloaded. A circuit
        /// from an earlier page does not make this page ready, so only circuits beyond <paramref name="previousOpened"/> count.
        /// </remarks>
        internal async Task WaitForAutoAsync(int previousOpened, CancellationToken cancellationToken = default)
        {
            EnsurePage();
            for (var i = 0; i < WasmReadyMaxPumps; i++)
            {
                await PumpAsync(1, cancellationToken).ConfigureAwait(false);
                if (CircuitProbe.OpenedIds.Count > previousOpened)
                {
                    autoPageUsesCircuit = true;
                    await WaitForCircuitAsync(previousOpened, cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (await IsWebAssemblyInteractiveAsync(cancellationToken).ConfigureAwait(false))
                {
                    autoPageUsesCircuit = false;
                    await PumpAsync(CircuitSettlePumps, cancellationToken).ConfigureAwait(false);
                    return;
                }
            }

            await CaptureFailureAsync("not-auto").ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Auto did not become interactive. circuits={CircuitProbe.OpenedIds.Count} states={await DescribeInitializerStatesAsync(cancellationToken).ConfigureAwait(false)}");
        }

        /// <summary>
        /// Asynchronously pumps the page until a circuit beyond the first <paramref name="previousOpened"/> is open and its listeners have been applied.
        /// </summary>
        /// <param name="previousOpened">The number of circuits that were open before the action being waited on.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the circuit is ready.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The circuit is not ready within <see cref="CircuitReadyMaxPumps"/> pumps.
        /// </exception>
        internal async Task WaitForCircuitAsync(int previousOpened, CancellationToken cancellationToken = default)
        {
            EnsurePage();
            var openedAt = -1;
            for (var i = 0; i < CircuitReadyMaxPumps; i++)
            {
                await PumpAsync(1, cancellationToken).ConfigureAwait(false);
                if (CircuitProbe.OpenedIds.Count > previousOpened && openedAt < 0)
                {
                    openedAt = i;
                }

                var inboundReady = previousOpened == 0 || CircuitProbe.InboundActivities >= CircuitReadyMinimumInbound;
                if (openedAt >= 0 && i - openedAt >= CircuitSettlePumps && inboundReady)
                {
                    return;
                }
            }

            await CaptureFailureAsync("not-interactive").ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Interactive Server did not become ready. Opened={CircuitProbe.OpenedIds.Count} (before {previousOpened}), inbound={CircuitProbe.InboundActivities}.");
        }

        /// <summary>
        /// Asynchronously waits until the WebAssembly runtime has started on the current document.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the page is interactive.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The page does not become interactive within <see cref="WasmReadyMaxPumps"/> pumps.
        /// </exception>
        internal async Task WaitForWebAssemblyAsync(CancellationToken cancellationToken = default)
        {
            EnsurePage();
            for (var i = 0; i < WasmReadyMaxPumps; i++)
            {
                await PumpAsync(1, cancellationToken).ConfigureAwait(false);
                if (await IsWebAssemblyInteractiveAsync(cancellationToken).ConfigureAwait(false))
                {
                    await PumpAsync(CircuitSettlePumps, cancellationToken).ConfigureAwait(false);
                    return;
                }
            }

            await CaptureFailureAsync("not-wasm").ConfigureAwait(false);
            throw new InvalidOperationException(
                $"WebAssembly did not become interactive. states={await DescribeInitializerStatesAsync(cancellationToken).ConfigureAwait(false)}");
        }

        /// <summary>
        /// Asynchronously pumps the page until Blazor has recorded that the WebAssembly files it downloads in the background have all loaded.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the download is recorded.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// A WebAssembly file fails to download, or the download is not recorded within <see cref="WasmDownloadMaxPumps"/> pumps.
        /// </exception>
        /// <remarks>
        /// Blazor records the finished download in the page's <c>localStorage</c> (<c>blazor-resource-hash</c>), once every
        /// framework resource has loaded, and picks WebAssembly on the next visit only when that record is there. Breakdance's JS
        /// initializer watches for the record and writes <c>webassembly-resources-cached</c> to the console, which this method
        /// waits for. A framework file with an error status, or none, fails at once and is named, because the record would
        /// never be written and the page would stay on Server without saying why.
        /// </remarks>
        internal async Task WaitForWebAssemblyDownloadAsync(CancellationToken cancellationToken = default)
        {
            var arrived = 0;
            for (var pumps = 0; pumps < WasmDownloadMaxPumps; pumps += WasmDownloadPumpsPerLook)
            {
                await ReadInitializerStatesAsync(cancellationToken).ConfigureAwait(false);
                if (webAssemblyResourcesCached)
                {
                    return;
                }

                var files = (await ReadNetworkAsync(cancellationToken).ConfigureAwait(false))
                    .Where(entry => Uri.TryCreate(entry.Url, UriKind.Absolute, out var url) && url.AbsolutePath.Contains(FrameworkPath, StringComparison.Ordinal))
                    .ToList();

                var failed = files.Where(entry => entry.Error is not null || entry.StatusCode is >= HttpStatusCode.BadRequest).ToList();
                if (failed.Count > 0)
                {
                    await CaptureFailureAsync("wasm-download-failed").ConfigureAwait(false);
                    throw new InvalidOperationException(
                        "WebAssembly files failed to download: " +
                        string.Join(", ", failed.Select(entry => $"{entry.Url} ({entry.Error ?? ((int?)entry.StatusCode)?.ToString(CultureInfo.InvariantCulture)})")));
                }

                arrived = files.Count(entry => entry.StatusCode is not null);
                await PumpAsync(WasmDownloadPumpsPerLook, cancellationToken).ConfigureAwait(false);
            }

            await CaptureFailureAsync("wasm-not-downloaded").ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Blazor did not record the WebAssembly download within {WasmDownloadMaxPumps} pumps. Framework files that arrived: {arrived}. " +
                $"States: {await DescribeInitializerStatesAsync(cancellationToken).ConfigureAwait(false)}.");
        }

        /// <summary>
        /// Asynchronously waits until the page is ready after a later navigation, counting circuits from before the navigation.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the page is interactive.
        /// </returns>
        private Task WaitUntilReadyAfterNavigationAsync(CancellationToken cancellationToken) =>
            Mode switch
            {
                InteractiveMode.WebAssembly => WaitForWebAssemblyAsync(cancellationToken),
                InteractiveMode.Auto => WaitForAutoAsync(navigationOpened, cancellationToken),
                _ => WaitForCircuitAsync(navigationOpened, cancellationToken)
            };

        #endregion

    }

}
