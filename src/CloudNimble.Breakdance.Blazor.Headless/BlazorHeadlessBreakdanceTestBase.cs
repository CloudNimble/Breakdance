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
    /// Hosts a Blazor Web App on loopback Kestrel and drives it with Starling through
    /// <see cref="AspNetCoreHeadlessBreakdanceTestBase"/>.
    /// </summary>
    /// <remarks>
    /// Call <see cref="UseRootComponent{TRoot}"/> (or inherit
    /// <see cref="BlazorHeadlessBreakdanceTestBase{TRoot}"/>) before setup.
    /// For WebAssembly or Auto, also call <see cref="UseClientAssembly{TClient}"/>.
    /// Setup starts the host, navigates, and waits until the selected runtime is interactive.
    /// </remarks>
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
        /// Fluent checks for circuit open and inbound hub activity.
        /// Meaningful for <see cref="InteractiveMode.Server"/> and Auto's cold visit.
        /// </summary>
        public CircuitAssertions Circuit { get; }

        /// <summary>
        /// Maximum pump iterations while waiting for a circuit.
        /// </summary>
        internal int CircuitReadyMaxPumps { get; set; } = 120;

        /// <summary>
        /// Inbound hub activities required after the first navigation before the circuit is treated as ready.
        /// </summary>
        internal int CircuitReadyMinimumInbound { get; set; } = 4;

        /// <summary>
        /// Pumps to wait after a circuit opens so <c>setListener</c> batches can apply.
        /// </summary>
        internal int CircuitSettlePumps { get; set; } = 20;

        /// <summary>
        /// Raw circuit counters. Prefer <see cref="Circuit"/> for assertions.
        /// </summary>
        public CircuitProbe CircuitProbe { get; } = new();

        /// <summary>
        /// Options the root <c>App</c> component reads for <c>@rendermode</c>.
        /// </summary>
        public BlazorHeadlessOptions HeadlessOptions { get; } = new();

        /// <summary>
        /// Which interactive runtime this document should use.
        /// Prefer <see cref="UseClientAssembly{TClient}"/> over setting this directly.
        /// </summary>
        public InteractiveMode Mode
        {
            get => HeadlessOptions.Mode;
            set => HeadlessOptions.Mode = value;
        }

        /// <summary>
        /// The Razor Components root mapped on the Kestrel host, when set.
        /// </summary>
        internal Type? RootComponentType => rootComponentType;

        /// <summary>
        /// Maximum pump iterations while waiting for WebAssembly interactivity.
        /// </summary>
        internal int WasmReadyMaxPumps { get; set; } = 240;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a new headless Blazor test base. Default <see cref="Mode"/> is Server.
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
        /// Registers the Blazor Client assembly and selects Server, WebAssembly, or Auto.
        /// Required for WebAssembly and Auto. Optional for Server when pages live in the Client project.
        /// </summary>
        /// <typeparam name="TClient">A public type from the Client assembly, typically <c>_Imports</c>.</typeparam>
        /// <param name="mode">Runtime to arm.</param>
        public void UseClientAssembly<TClient>(InteractiveMode mode)
            where TClient : class
        {
            clientAssemblyMarker = typeof(TClient);
            Mode = mode;
        }

        /// <summary>
        /// Sets the Razor Components root mapped on the Kestrel host (the HTML shell).
        /// </summary>
        /// <typeparam name="TRoot">The root component, typically <c>App</c>.</typeparam>
        public void UseRootComponent<TRoot>()
            where TRoot : IComponent
        {
            rootComponentType = typeof(TRoot);
            ApplicationName = typeof(TRoot).Assembly.GetName().Name;
        }

        /// <summary>
        /// Pumps until the selected runtime has armed document listeners.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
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
        /// True when this mode registers Interactive Server services.
        /// </summary>
        private bool NeedsServer => Mode is InteractiveMode.Server or InteractiveMode.Auto;

        /// <summary>
        /// True when this mode registers Interactive WebAssembly services.
        /// </summary>
        private bool NeedsWasm => Mode is InteractiveMode.WebAssembly or InteractiveMode.Auto;

        /// <summary>
        /// True when circuit inbound assertions apply.
        /// </summary>
        private bool UsesCircuitEvents =>
            Mode is InteractiveMode.Server
            || (Mode is InteractiveMode.Auto && CircuitProbe.OpenedIds.Count > 0);

        /// <summary>
        /// True when the runtime probe reports interactive WebAssembly.
        /// </summary>
        internal async Task<bool> IsWebAssemblyInteractiveAsync(CancellationToken cancellationToken = default)
        {
            var hits = await QueryAsync("[data-renderer][data-interactive='true']", cancellationToken).ConfigureAwait(false);
            return hits.Any(hit => hit.Text.Contains("WebAssembly", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Maps <typeparamref name="TRoot"/> with the render modes this <see cref="Mode"/> needs.
        /// </summary>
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
        /// Probe text, or empty.
        /// </summary>
        internal async Task<string> ReadRendererAsync(CancellationToken cancellationToken = default)
        {
            var hits = await QueryAsync("[data-renderer]", cancellationToken).ConfigureAwait(false);
            return hits.Count == 0 ? string.Empty : hits[0].Text;
        }

        /// <summary>
        /// Auto: ready when a circuit is open or the page reports WebAssembly.
        /// </summary>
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
        /// Pumps until a circuit newer than <paramref name="previousOpened"/> is open and listeners have been applied.
        /// </summary>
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
        /// WebAssembly: <c>data-renderer=WebAssembly</c> and interactive.
        /// </summary>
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
        /// After a later navigation, wait with the pre-nav circuit count for Server/Auto.
        /// </summary>
        private Task WaitUntilReadyAfterNavigationAsync(CancellationToken cancellationToken) =>
            Mode switch
            {
                InteractiveMode.WebAssembly => WaitForWebAssemblyAsync(cancellationToken),
                InteractiveMode.Auto => WaitForAutoAsync(cancellationToken),
                _ => WaitForCircuitAsync(navigationOpened, cancellationToken)
            };

        /// <summary>
        /// Fails fast when Starling cannot instantiate the .NET WASM runtime.
        /// </summary>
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
