using Bunit;
using Bunit.TestDoubles;
using CloudNimble.Breakdance.Assemblies;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.JSInterop;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor
{

    /// <summary>
    /// A base class for bUnit tests of Blazor components that hosts a <see cref="BunitContext"/> on top of
    /// <see cref="BreakdanceTestBase"/>'s <see cref="IHost"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class CounterTests : BlazorBreakdanceTestBase
    /// {
    ///     [TestInitialize]
    ///     public Task SetupAsync() => TestSetupAsync();
    ///
    ///     [TestCleanup]
    ///     public Task TearDownAsync() => TestTearDownAsync();
    ///
    ///     [TestMethod]
    ///     public void Counter_RendersTheHeading()
    ///     {
    ///         var cut = Render&lt;Counter&gt;();
    ///         cut.Find("h1").TextContent.Contains("Counter");
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// <para>
    /// <see cref="TestSetupAsync()"/> creates the <see cref="BunitContext"/>, registers bUnit's
    /// <see cref="IJSRuntime"/> and <see cref="TimeProvider"/> on the test host, uses the host as bUnit's fallback
    /// <see cref="IServiceProvider"/>, and sets <see cref="RendererInfo"/> to an interactive Server renderer so
    /// components can read <see cref="ComponentBase.RendererInfo"/>.
    /// </para>
    /// <para>
    /// Call <see cref="TestSetupAsync()"/> from <c>[TestInitialize]</c> and <see cref="TestTearDownAsync()"/> from
    /// <c>[TestCleanup]</c>. The synchronous <see cref="TestSetup()"/> and <see cref="TestTearDown()"/> methods
    /// block on those.
    /// </para>
    /// </remarks>
    public class BlazorBreakdanceTestBase : BreakdanceTestBase
    {

        #region Fields

        private bool rendererInfoSet;

        private ForwardingTimeProvider? timeProvider;

        #endregion

        #region Properties

        /// <summary>
        /// The bUnit <see cref="BunitContext"/> for the currently executing test, or <see langword="null"/> before
        /// <see cref="TestSetupAsync()"/> and after teardown.
        /// </summary>
        public BunitContext? BUnitTestContext { get; private set; }

        /// <summary>
        /// The bUnit JSInterop for the currently executing test.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public BunitJSInterop JSInterop => RequireBunitContext().JSInterop;

        /// <summary>
        /// The latest captured navigation, or throws when nothing has been navigated since setup.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run, or no navigation has been recorded.</exception>
        public NavigationHistory LastNavigation =>
            NavigationHistory.FirstOrDefault()
            ?? throw new InvalidOperationException("No navigation has been recorded. Call NavigateTo or Refresh first.");

        /// <summary>
        /// The bUnit <see cref="NavigationManager"/> for the currently executing test.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public BunitNavigationManager Navigation =>
            RequireBunitContext().Services.GetRequiredService<BunitNavigationManager>();

        /// <summary>
        /// The captured navigation history. The first entry is the latest navigation.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public IReadOnlyCollection<NavigationHistory> NavigationHistory => Navigation.History;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a new <see cref="BlazorBreakdanceTestBase"/> and registers factories that resolve bUnit's
        /// <see cref="IJSRuntime"/> and the test <see cref="TimeProvider"/> from the host once
        /// <see cref="TestSetupAsync()"/> has run.
        /// </summary>
        public BlazorBreakdanceTestBase()
        {
            TestHostBuilder.ConfigureServices(services =>
            {
                services.AddSingleton<IJSRuntime>(_ => ResolveBunitJsRuntime());
                services.AddSingleton(TimeProvider.System);
            });
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds bUnit's authentication and authorization fakes and returns the context that controls them.
        /// </summary>
        /// <returns>The bUnit authorization context, initially unauthenticated.</returns>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public BunitAuthorizationContext AddAuthorization() => RequireBunitContext().AddAuthorization();

        /// <summary>
        /// Adds bUnit's authentication fakes and authorizes a user that carries the supplied claims.
        /// </summary>
        /// <param name="claims">The claims to attach to the authenticated user. Role claims are also applied with <see cref="BunitAuthorizationContext.SetRoles(string[])"/>.</param>
        /// <returns>The bUnit authorization context.</returns>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public BunitAuthorizationContext AddAuthorization(IEnumerable<Claim> claims)
        {
            ArgumentNullException.ThrowIfNull(claims);

            var auth = AddAuthorization();
            var list = claims.ToList();
            var userName = list.FirstOrDefault(claim => claim.Type == ClaimTypes.Name)?.Value
                ?? list.FirstOrDefault(claim => claim.Type == ClaimTypes.NameIdentifier)?.Value
                ?? "BreakdanceTests";
            auth.SetAuthorized(userName);
            if (list.Count > 0)
            {
                auth.SetClaims([.. list]);
            }

            var roles = list
                .Where(claim => claim.Type == ClaimTypes.Role)
                .Select(claim => claim.Value)
                .ToArray();
            if (roles.Length > 0)
            {
                auth.SetRoles(roles);
            }

            return auth;
        }

        /// <summary>
        /// Adds bUnit's <see cref="PersistentComponentState"/> test double so prerendered state can be seeded and asserted.
        /// </summary>
        /// <returns>The bUnit persistent component state.</returns>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public BunitPersistentComponentState AddPersistentComponentState() =>
            RequireBunitContext().AddBunitPersistentComponentState();

        /// <summary>
        /// Get the keyed service of type <typeparamref name="T"/> from the bUnit container, falling back to the test host.
        /// </summary>
        /// <typeparam name="T">The type of service object to get.</typeparam>
        /// <param name="key">The key of the service to get.</param>
        /// <returns>A service object of type <typeparamref name="T"/>, or <see langword="null"/> if none is registered.</returns>
        public override T GetKeyedService<T>(string key) where T : class
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            if (BUnitTestContext is not null)
            {
                var fromBunit = BUnitTestContext.Services.GetKeyedService<T>(key);
                if (fromBunit is not null)
                {
                    return fromBunit;
                }
            }

            return base.GetKeyedService<T>(key);
        }

        /// <summary>
        /// Get the keyed services of type <typeparamref name="T"/> from the bUnit container, falling back to the test host.
        /// </summary>
        /// <typeparam name="T">The type of service object to get.</typeparam>
        /// <param name="key">The key of the services to get.</param>
        /// <returns>An <see cref="IEnumerable{T}"/> of type <typeparamref name="T"/>.</returns>
        public override IEnumerable<T> GetKeyedServices<T>(string key) where T : class
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            if (BUnitTestContext is not null)
            {
                var fromBunit = BUnitTestContext.Services.GetKeyedServices<T>(key).ToList();
                if (fromBunit.Count > 0)
                {
                    return fromBunit;
                }
            }

            return base.GetKeyedServices<T>(key) ?? [];
        }

        /// <summary>
        /// Get service of type <typeparamref name="T"/> from the bUnit container, falling back to the test host.
        /// </summary>
        /// <typeparam name="T">The type of service object to get.</typeparam>
        /// <returns>A service object of type <typeparamref name="T"/>, or <see langword="null"/> if none is registered.</returns>
        public override T GetService<T>() where T : class =>
            BUnitTestContext?.Services.GetService<T>() ?? base.GetService<T>();

        /// <summary>
        /// Get services of type <typeparamref name="T"/> from the bUnit container, falling back to the test host when
        /// bUnit has no registration of that type.
        /// </summary>
        /// <typeparam name="T">The type of service object to get.</typeparam>
        /// <returns>An enumeration of services of type <typeparamref name="T"/>.</returns>
        public override IEnumerable<T> GetServices<T>() where T : class
        {
            if (BUnitTestContext is not null)
            {
                var fromBunit = BUnitTestContext.Services.GetServices<T>().ToList();
                if (fromBunit.Count > 0)
                {
                    return fromBunit;
                }
            }

            return base.GetServices<T>() ?? [];
        }

        /// <summary>
        /// Navigates with enhanced navigation (<see cref="NavigationOptions.ForceLoad"/> is <see langword="false"/>),
        /// the Blazor Web App default.
        /// </summary>
        /// <param name="uri">The destination URI.</param>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public void NavigateTo(string uri) => NavigateTo(uri, forceLoad: false);

        /// <summary>
        /// Navigates to <paramref name="uri"/>. Pass <paramref name="forceLoad"/> as <see langword="true"/> to bypass
        /// enhanced navigation and force a full-page load.
        /// </summary>
        /// <param name="uri">The destination URI.</param>
        /// <param name="forceLoad">When <see langword="true"/>, bypasses enhanced navigation.</param>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public void NavigateTo(string uri, bool forceLoad)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uri);
            Navigation.NavigateTo(uri, forceLoad);
            FlushNavigation();
        }

        /// <summary>
        /// Navigates to <paramref name="uri"/> with the specified <see cref="NavigationOptions"/>.
        /// </summary>
        /// <param name="uri">The destination URI.</param>
        /// <param name="options">Force-load, replace-history, and history-entry state for this navigation.</param>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public void NavigateTo(string uri, NavigationOptions options)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uri);
            Navigation.NavigateTo(uri, options);
            FlushNavigation();
        }

        /// <summary>
        /// Signals that the current location was not found, using bUnit's <see cref="NavigationManager"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public void NotFound() => Navigation.NotFound();

        /// <summary>
        /// Refreshes the current URI. <see cref="NavigationManager.Refresh(bool)"/> always force-loads and replaces
        /// the current history entry; the <paramref name="forceLoad"/> argument is accepted for API parity.
        /// </summary>
        /// <param name="forceLoad">Accepted for parity with <see cref="NavigationManager.Refresh(bool)"/>. The runtime always force-loads.</param>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public void Refresh(bool forceLoad = false)
        {
            Navigation.Refresh(forceLoad);
            FlushNavigation();
        }

        /// <summary>
        /// Renders a component of type <typeparamref name="TComponent"/> inside the current <see cref="BunitContext"/>.
        /// </summary>
        /// <typeparam name="TComponent">The component type to render.</typeparam>
        /// <returns>The rendered component.</returns>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public IRenderedComponent<TComponent> Render<TComponent>()
            where TComponent : IComponent
        {
            var context = RequireBunitContext();
            EnsureDefaultRendererInfo(context);
            return context.Render<TComponent>();
        }

        /// <summary>
        /// Renders a component of type <typeparamref name="TComponent"/> with the specified parameters.
        /// </summary>
        /// <typeparam name="TComponent">The component type to render.</typeparam>
        /// <param name="parameterBuilder">The type-safe parameter builder.</param>
        /// <returns>The rendered component.</returns>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public IRenderedComponent<TComponent> Render<TComponent>(Action<ComponentParameterCollectionBuilder<TComponent>> parameterBuilder)
            where TComponent : IComponent
        {
            var context = RequireBunitContext();
            EnsureDefaultRendererInfo(context);
            return context.Render(parameterBuilder);
        }

        /// <summary>
        /// Sets the <see cref="RendererInfo"/> used when components read <see cref="ComponentBase.RendererInfo"/>.
        /// </summary>
        /// <param name="rendererName">The renderer name, such as <c>Server</c>, <c>Static</c>, or <c>WebAssembly</c>.</param>
        /// <param name="isInteractive">Whether the renderer is interactive.</param>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public void SetRendererInfo(string rendererName, bool isInteractive)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rendererName);
            RequireBunitContext().SetRendererInfo(new RendererInfo(rendererName, isInteractive));
            rendererInfoSet = true;
        }

        /// <summary>
        /// Sets the <see cref="RendererInfo"/> used when components read <see cref="ComponentBase.RendererInfo"/>.
        /// </summary>
        /// <param name="rendererInfo">The renderer info to apply.</param>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public void SetRendererInfo(RendererInfo rendererInfo)
        {
            ArgumentNullException.ThrowIfNull(rendererInfo);
            RequireBunitContext().SetRendererInfo(rendererInfo);
            rendererInfoSet = true;
        }

        /// <summary>
        /// Replaces the <see cref="TimeProvider"/> visible to components rendered by bUnit.
        /// </summary>
        /// <param name="timeProvider">The clock to inject.</param>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="TestSetupAsync()"/> has not run.</exception>
        public void SetTimeProvider(TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(timeProvider);
            RequireBunitContext();
            this.timeProvider!.Inner = timeProvider;
        }

        /// <summary>
        /// Instantiates the <see cref="BunitContext"/> in <see cref="JSRuntimeMode.Loose"/> and registers the test
        /// host as bUnit's fallback <see cref="IServiceProvider"/>.
        /// </summary>
        /// <remarks>
        /// With MSTest, use [TestInitialize].
        /// With NUnit, use [SetUp].
        /// With xUnit, good luck: https://xunit.net/docs/shared-context
        /// This method calls <see cref="TestSetupAsync()"/> synchronously.
        /// </remarks>
        public override void TestSetup() => TestSetupAsync().GetAwaiter().GetResult();

        /// <summary>
        /// Instantiates the <see cref="BunitContext"/> with the specified JSInterop mode and registers the test host
        /// as bUnit's fallback <see cref="IServiceProvider"/>.
        /// </summary>
        /// <param name="jsRuntimeMode">The bUnit JSInterop mode for this test.</param>
        public void TestSetup(JSRuntimeMode jsRuntimeMode) =>
            TestSetupAsync(jsRuntimeMode).GetAwaiter().GetResult();

        /// <summary>
        /// Instantiates the <see cref="BunitContext"/> in <see cref="JSRuntimeMode.Loose"/> and registers the test
        /// host as bUnit's fallback <see cref="IServiceProvider"/>.
        /// </summary>
        /// <remarks>
        /// With MSTest, use [TestInitialize] with async Task return type.
        /// With NUnit, use [SetUp] with async Task return type.
        /// With xUnit, good luck: https://xunit.net/docs/shared-context
        /// </remarks>
        public override Task TestSetupAsync() => TestSetupAsync(JSRuntimeMode.Loose);

        /// <summary>
        /// Instantiates the <see cref="BunitContext"/> with the specified JSInterop mode and registers the test host
        /// as bUnit's fallback <see cref="IServiceProvider"/>.
        /// </summary>
        /// <param name="jsRuntimeMode">The bUnit JSInterop mode for this test.</param>
        /// <returns>A task that completes when the bUnit context and test host are ready.</returns>
        public async Task TestSetupAsync(JSRuntimeMode jsRuntimeMode)
        {
            await DisposeBunitContextAsync().ConfigureAwait(false);

            BUnitTestContext = new BunitContext();
            BUnitTestContext.JSInterop.Mode = jsRuntimeMode;
            timeProvider = new ForwardingTimeProvider();
            rendererInfoSet = false;
            BUnitTestContext.Services.AddSingleton<TimeProvider>(timeProvider);
            await base.TestSetupAsync().ConfigureAwait(false);
            ArgumentNullException.ThrowIfNull(TestHost);
            BUnitTestContext.Services.AddFallbackServiceProvider(TestHost.Services);
        }

        /// <summary>
        /// Disposes the <see cref="BunitContext"/>.
        /// </summary>
        /// <remarks>
        /// With MSTest, use [TestCleanup].
        /// With NUnit, use [TearDown].
        /// With xUnit, good luck: https://xunit.net/docs/shared-context
        /// This method calls <see cref="TestTearDownAsync"/> synchronously.
        /// </remarks>
        public override void TestTearDown() => TestTearDownAsync().GetAwaiter().GetResult();

        /// <summary>
        /// Disposes the <see cref="BunitContext"/>.
        /// </summary>
        /// <remarks>
        /// With MSTest, use [TestCleanup] with async Task return type.
        /// With NUnit, use [TearDown] with async Task return type.
        /// With xUnit, good luck: https://xunit.net/docs/shared-context
        /// </remarks>
        public override async Task TestTearDownAsync()
        {
            await base.TestTearDownAsync().ConfigureAwait(false);
            await DisposeBunitContextAsync().ConfigureAwait(false);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Removes references to the <see cref="BunitContext"/> and then the test host.
        /// </summary>
        /// <param name="disposing">Whether or not we are actively disposing of resources.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                BUnitTestContext?.Dispose();
                BUnitTestContext = null;
                timeProvider = null;
                rendererInfoSet = false;
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Asynchronously disposes the <see cref="BunitContext"/> and then the test host.
        /// </summary>
        protected override async ValueTask DisposeAsyncCore()
        {
            await DisposeBunitContextAsync().ConfigureAwait(false);
            await base.DisposeAsyncCore().ConfigureAwait(false);
        }

        /// <summary>
        /// Disposes the current <see cref="BunitContext"/> if one exists.
        /// </summary>
        private async Task DisposeBunitContextAsync()
        {
            if (BUnitTestContext is null)
            {
                return;
            }

            await BUnitTestContext.DisposeAsync().ConfigureAwait(false);
            BUnitTestContext = null;
            timeProvider = null;
            rendererInfoSet = false;
        }

        /// <summary>
        /// Drains bUnit's renderer dispatcher so <see cref="NavigationHistory"/> reflects a just-issued navigation.
        /// </summary>
        private void FlushNavigation()
        {
            RequireBunitContext().Renderer.Dispatcher.InvokeAsync(static () => { }).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Sets an interactive Server <see cref="RendererInfo"/> the first time a component is rendered, unless the test already chose one.
        /// </summary>
        /// <param name="context">The current bUnit context.</param>
        private void EnsureDefaultRendererInfo(BunitContext context)
        {
            if (rendererInfoSet)
            {
                return;
            }

            context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            rendererInfoSet = true;
        }

        /// <summary>
        /// Returns the current <see cref="BunitContext"/>, or throws if <see cref="TestSetupAsync()"/> has not run.
        /// </summary>
        /// <returns>The current bUnit context.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the bUnit context has not been created yet.</exception>
        private BunitContext RequireBunitContext()
        {
            if (BUnitTestContext is null)
            {
                throw new InvalidOperationException($"Call {nameof(TestSetupAsync)} before using bUnit helpers.");
            }

            return BUnitTestContext;
        }

        /// <summary>
        /// Returns bUnit's <see cref="IJSRuntime"/>, or throws if <see cref="TestSetupAsync()"/> has not run.
        /// </summary>
        /// <returns>The <see cref="IJSRuntime"/> from the current <see cref="BunitContext"/>.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the bUnit context has not been created yet.</exception>
        private IJSRuntime ResolveBunitJsRuntime()
        {
            if (BUnitTestContext is null)
            {
                throw new InvalidOperationException($"Call {nameof(TestSetupAsync)} before resolving {nameof(IJSRuntime)} from the test host.");
            }

            return BUnitTestContext.JSInterop.JSRuntime;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// A <see cref="TimeProvider"/> that forwards to a replaceable inner clock so tests can swap time after setup.
        /// </summary>
        private sealed class ForwardingTimeProvider : TimeProvider
        {

            public TimeProvider Inner { get; set; } = TimeProvider.System;

            public override TimeZoneInfo LocalTimeZone => Inner.LocalTimeZone;

            public override long TimestampFrequency => Inner.TimestampFrequency;

            public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
                Inner.CreateTimer(callback, state, dueTime, period);

            public override long GetTimestamp() => Inner.GetTimestamp();

            public override DateTimeOffset GetUtcNow() => Inner.GetUtcNow();

        }

        #endregion

    }

}
