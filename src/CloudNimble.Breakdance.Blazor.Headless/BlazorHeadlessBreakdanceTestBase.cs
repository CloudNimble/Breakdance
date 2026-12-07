using CloudNimble.Breakdance.AspNetCore.Headless;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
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

        private Type? clientAssemblyMarker;

        private int navigationOpened;

        private int pageActionInbound;

        private int pageActionOpened;

        private Type? rootComponentType;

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
        /// Asynchronously pumps the page until the selected runtime has attached its document event listeners.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the page is interactive.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The runtime does not become interactive within the pump limit, or Starling cannot start the WebAssembly runtime.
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
                InteractiveMode.Auto => WaitForAutoAsync(cancellationToken),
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
        /// <see langword="true"/> for <see cref="InteractiveMode.Server"/>, or for <see cref="InteractiveMode.Auto"/> once a circuit has opened; otherwise, <see langword="false"/>.
        /// </value>
        private bool UsesCircuitEvents =>
            Mode is InteractiveMode.Server
            || (Mode is InteractiveMode.Auto && CircuitProbe.OpenedIds.Count > 0);

        /// <summary>
        /// Asynchronously determines whether the page's renderer probe reports interactive WebAssembly.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces <see langword="true"/> if an interactive <c>[data-renderer]</c> element reports WebAssembly; otherwise, <see langword="false"/>.
        /// </returns>
        internal async Task<bool> IsWebAssemblyInteractiveAsync(CancellationToken cancellationToken = default)
        {
            var hits = await QueryAsync("[data-renderer][data-interactive='true']", cancellationToken).ConfigureAwait(false);
            return hits.Any(hit => hit.Text.Contains("WebAssembly", StringComparison.OrdinalIgnoreCase));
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
        /// Asynchronously waits until an <see cref="InteractiveMode.Auto"/> page is ready: a circuit is open, or the page reports interactive WebAssembly.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the page is interactive.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The page does not become interactive within <see cref="WasmReadyMaxPumps"/> pumps, or Starling cannot start the WebAssembly runtime.
        /// </exception>
        internal async Task WaitForAutoAsync(CancellationToken cancellationToken = default)
        {
            EnsurePage();
            var previousOpened = CircuitProbe.OpenedIds.Count;
            if (previousOpened > 0)
            {
                await WaitForCircuitAsync(previousOpened - 1, cancellationToken).ConfigureAwait(false);
                return;
            }

            for (var i = 0; i < WasmReadyMaxPumps; i++)
            {
                await PumpAsync(1, cancellationToken).ConfigureAwait(false);
                await ThrowIfWasmUnsupportedAsync(cancellationToken).ConfigureAwait(false);
                if (CircuitProbe.OpenedIds.Count > previousOpened)
                {
                    await WaitForCircuitAsync(previousOpened, cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (await IsWebAssemblyInteractiveAsync(cancellationToken).ConfigureAwait(false))
                {
                    await PumpAsync(CircuitSettlePumps, cancellationToken).ConfigureAwait(false);
                    return;
                }
            }

            await CaptureFailureAsync("not-auto").ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Auto did not become interactive. circuits={CircuitProbe.OpenedIds.Count} renderer={await ReadRendererAsync(cancellationToken).ConfigureAwait(false)}");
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
        /// Asynchronously waits until the page's renderer probe reports interactive WebAssembly.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that completes when the page is interactive.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The page does not become interactive within <see cref="WasmReadyMaxPumps"/> pumps, or Starling cannot start the WebAssembly runtime.
        /// </exception>
        internal async Task WaitForWebAssemblyAsync(CancellationToken cancellationToken = default)
        {
            EnsurePage();
            for (var i = 0; i < WasmReadyMaxPumps; i++)
            {
                await PumpAsync(1, cancellationToken).ConfigureAwait(false);
                await ThrowIfWasmUnsupportedAsync(cancellationToken).ConfigureAwait(false);
                if (await IsWebAssemblyInteractiveAsync(cancellationToken).ConfigureAwait(false))
                {
                    await PumpAsync(CircuitSettlePumps, cancellationToken).ConfigureAwait(false);
                    return;
                }
            }

            await CaptureFailureAsync("not-wasm").ConfigureAwait(false);
            throw new InvalidOperationException(
                $"WebAssembly did not become interactive. renderer={await ReadRendererAsync(cancellationToken).ConfigureAwait(false)}");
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
                InteractiveMode.Auto => WaitForAutoAsync(cancellationToken),
                _ => WaitForCircuitAsync(navigationOpened, cancellationToken)
            };

        /// <summary>
        /// Asynchronously throws an exception when the console shows that Starling cannot start the .NET WebAssembly runtime.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task that represents the asynchronous check.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The console reports that WebAssembly exception handling is not supported.
        /// </exception>
        private async Task ThrowIfWasmUnsupportedAsync(CancellationToken cancellationToken)
        {
            var console = await ReadConsoleAsync(cancellationToken).ConfigureAwait(false);
            if (console.Any(entry => entry.Message.Contains("WASM exception handling", StringComparison.OrdinalIgnoreCase)
                || entry.Message.Contains("exception refs not supported", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException(
                    "Starling does not support WASM exception handling, so the .NET WebAssembly runtime cannot start.");
            }
        }

        #endregion

    }

}
