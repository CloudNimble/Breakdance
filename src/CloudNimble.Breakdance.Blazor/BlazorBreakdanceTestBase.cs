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
    /// Provides a base for bUnit tests of Blazor components that hosts a <see cref="BunitContext"/> on top of the
    /// <see cref="IHost"/> from <see cref="BreakdanceTestBase"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class CounterTests : BlazorBreakdanceTestBase
    /// {
    ///     [TestInitialize]
    ///     public Task SetupAsync() =&gt; TestSetupAsync();
    ///
    ///     [TestCleanup]
    ///     public Task TearDownAsync() =&gt; TestTearDownAsync();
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
        /// Gets the bUnit context for the current test.
        /// </summary>
        /// <value>
        /// The <see cref="BunitContext"/>, or <see langword="null"/> before <see cref="TestSetupAsync()"/> and after teardown.
        /// </value>
        public BunitContext? BUnitTestContext { get; private set; }

        /// <summary>
        /// Gets the bUnit JavaScript interop for the current test.
        /// </summary>
        /// <value>
        /// The <see cref="BunitJSInterop"/> of <see cref="BUnitTestContext"/>, used to set up and verify JavaScript calls.
        /// </value>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public BunitJSInterop JSInterop => RequireBunitContext().JSInterop;

        /// <summary>
        /// Gets the most recent navigation captured since setup.
        /// </summary>
        /// <value>
        /// The first entry of <see cref="NavigationHistory"/>.
        /// </value>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// -or-
        /// No navigation has been recorded.
        /// </exception>
        public NavigationHistory LastNavigation =>
            NavigationHistory.FirstOrDefault()
            ?? throw new InvalidOperationException("No navigation has been recorded. Call NavigateTo or Refresh first.");

        /// <summary>
        /// Gets the bUnit <see cref="NavigationManager"/> for the current test.
        /// </summary>
        /// <value>
        /// The <see cref="BunitNavigationManager"/> registered in <see cref="BUnitTestContext"/>.
        /// </value>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public BunitNavigationManager Navigation =>
            RequireBunitContext().Services.GetRequiredService<BunitNavigationManager>();

        /// <summary>
        /// Gets the navigations captured since setup.
        /// </summary>
        /// <value>
        /// The captured navigations, latest first.
        /// </value>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public IReadOnlyCollection<NavigationHistory> NavigationHistory => Navigation.History;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BlazorBreakdanceTestBase"/> class and registers factories on the test host that
        /// resolve the bUnit <see cref="IJSRuntime"/> and the test <see cref="TimeProvider"/> once <see cref="TestSetupAsync()"/> has run.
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
        /// Adds the bUnit authentication and authorization test doubles and returns the context that controls them.
        /// </summary>
        /// <returns>
        /// The bUnit authorization context, initially unauthenticated.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public BunitAuthorizationContext AddAuthorization() => RequireBunitContext().AddAuthorization();

        /// <summary>
        /// Adds the bUnit authentication and authorization test doubles and authorizes a user that carries the specified claims.
        /// </summary>
        /// <param name="claims">The claims of the authenticated user. Role claims are also applied with <see cref="BunitAuthorizationContext.SetRoles(string[])"/>.</param>
        /// <returns>
        /// The bUnit authorization context, authorized as the user.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="claims"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        /// <example>
        /// <code>
        /// AddAuthorization([new Claim(ClaimTypes.Name, "ada"), new Claim(ClaimTypes.Role, "Admin")]);
        /// var cut = Render&lt;AdminPanel&gt;();
        /// </code>
        /// </example>
        /// <remarks>
        /// The user name comes from the <see cref="ClaimTypes.Name"/> claim, then the <see cref="ClaimTypes.NameIdentifier"/> claim, and is
        /// <c>BreakdanceTests</c> when neither is present.
        /// </remarks>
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
        /// Adds the bUnit <see cref="PersistentComponentState"/> test double, so prerendered state can be seeded and asserted.
        /// </summary>
        /// <returns>
        /// The bUnit persistent component state.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public BunitPersistentComponentState AddPersistentComponentState() =>
            RequireBunitContext().AddBunitPersistentComponentState();

        /// <summary>
        /// Gets the keyed service of type <typeparamref name="T"/> from the bUnit container, falling back to the test host.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <param name="key">The key the service was registered with.</param>
        /// <returns>
        /// The registered service, or <see langword="null"/> if neither container registers one.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="key"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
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
        /// Gets the keyed services of type <typeparamref name="T"/> from the bUnit container, falling back to the test host when bUnit registers none.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <param name="key">The key the services were registered with.</param>
        /// <returns>
        /// The registered services, or an empty sequence if neither container registers any.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="key"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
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
        /// Gets the service of type <typeparamref name="T"/> from the bUnit container, falling back to the test host.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <returns>
        /// The registered service, or <see langword="null"/> if neither container registers one.
        /// </returns>
        public override T GetService<T>() where T : class =>
            BUnitTestContext?.Services.GetService<T>() ?? base.GetService<T>();

        /// <summary>
        /// Gets all services of type <typeparamref name="T"/> from the bUnit container, falling back to the test host when bUnit registers none.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <returns>
        /// The registered services, or an empty sequence if neither container registers any.
        /// </returns>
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
        /// Navigates to <paramref name="uri"/> with enhanced navigation (<see cref="NavigationOptions.ForceLoad"/> is <see langword="false"/>),
        /// the Blazor Web App default.
        /// </summary>
        /// <param name="uri">The destination URI.</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="uri"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public void NavigateTo(string uri) => NavigateTo(uri, forceLoad: false);

        /// <summary>
        /// Navigates to <paramref name="uri"/>, optionally bypassing enhanced navigation with a full-page load.
        /// </summary>
        /// <param name="uri">The destination URI.</param>
        /// <param name="forceLoad"><see langword="true"/> to bypass enhanced navigation and force a full-page load; otherwise, <see langword="false"/>.</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="uri"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public void NavigateTo(string uri, bool forceLoad)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uri);
            Navigation.NavigateTo(uri, forceLoad);
            FlushNavigation();
        }

        /// <summary>
        /// Navigates to <paramref name="uri"/> with the specified navigation options.
        /// </summary>
        /// <param name="uri">The destination URI.</param>
        /// <param name="options">The force-load, replace-history, and history-entry state settings for the navigation.</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="uri"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public void NavigateTo(string uri, NavigationOptions options)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uri);
            Navigation.NavigateTo(uri, options);
            FlushNavigation();
        }

        /// <summary>
        /// Signals through the bUnit <see cref="NavigationManager"/> that the current location was not found.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public void NotFound() => Navigation.NotFound();

        /// <summary>
        /// Refreshes the current URI, replacing the current history entry.
        /// </summary>
        /// <param name="forceLoad">A value accepted for parity with <see cref="NavigationManager.Refresh(bool)"/>. The runtime always force-loads.</param>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public void Refresh(bool forceLoad = false)
        {
            Navigation.Refresh(forceLoad);
            FlushNavigation();
        }

        /// <summary>
        /// Renders a component of type <typeparamref name="TComponent"/> in the current <see cref="BunitContext"/>.
        /// </summary>
        /// <typeparam name="TComponent">The type of component to render.</typeparam>
        /// <returns>
        /// The rendered component.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        /// <remarks>
        /// Unless the test has called <see cref="SetRendererInfo(RendererInfo)"/>, components see an interactive <c>Server</c> renderer.
        /// </remarks>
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
        /// <typeparam name="TComponent">The type of component to render.</typeparam>
        /// <param name="parameterBuilder">A delegate that sets the component's parameters through a type-safe builder.</param>
        /// <returns>
        /// The rendered component.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        /// <example>
        /// <code>
        /// var cut = Render&lt;Counter&gt;(parameters =&gt; parameters.Add(p =&gt; p.IncrementAmount, 5));
        /// </code>
        /// </example>
        public IRenderedComponent<TComponent> Render<TComponent>(Action<ComponentParameterCollectionBuilder<TComponent>> parameterBuilder)
            where TComponent : IComponent
        {
            var context = RequireBunitContext();
            EnsureDefaultRendererInfo(context);
            return context.Render(parameterBuilder);
        }

        /// <summary>
        /// Sets the renderer that components see through <see cref="ComponentBase.RendererInfo"/>, by name and interactivity.
        /// </summary>
        /// <param name="rendererName">The renderer name, such as <c>Server</c>, <c>Static</c>, or <c>WebAssembly</c>.</param>
        /// <param name="isInteractive"><see langword="true"/> if the renderer is interactive; otherwise, <see langword="false"/>.</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="rendererName"/> is <see langword="null"/>, empty, or white space.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public void SetRendererInfo(string rendererName, bool isInteractive)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rendererName);
            RequireBunitContext().SetRendererInfo(new RendererInfo(rendererName, isInteractive));
            rendererInfoSet = true;
        }

        /// <summary>
        /// Sets the renderer that components see through <see cref="ComponentBase.RendererInfo"/>.
        /// </summary>
        /// <param name="rendererInfo">The renderer information to apply.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="rendererInfo"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        public void SetRendererInfo(RendererInfo rendererInfo)
        {
            ArgumentNullException.ThrowIfNull(rendererInfo);
            RequireBunitContext().SetRendererInfo(rendererInfo);
            rendererInfoSet = true;
        }

        /// <summary>
        /// Replaces the <see cref="TimeProvider"/> that components rendered by bUnit receive.
        /// </summary>
        /// <param name="timeProvider">The clock to give components, such as a <c>FakeTimeProvider</c>.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="timeProvider"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        /// <remarks>
        /// Components that already injected the clock see the change, because they hold a forwarding provider.
        /// </remarks>
        public void SetTimeProvider(TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(timeProvider);
            RequireBunitContext();
            this.timeProvider!.Inner = timeProvider;
        }

        /// <summary>
        /// Creates the <see cref="BunitContext"/> in <see cref="JSRuntimeMode.Loose"/> mode, starts the test host, and registers the host as bUnit's fallback <see cref="IServiceProvider"/>.
        /// </summary>
        /// <remarks>
        /// Blocks on <see cref="TestSetupAsync()"/>. Call it from <c>[TestInitialize]</c> in MSTest or <c>[SetUp]</c> in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public override void TestSetup() => TestSetupAsync().GetAwaiter().GetResult();

        /// <summary>
        /// Creates the <see cref="BunitContext"/> with the specified JavaScript interop mode, starts the test host, and registers the host as bUnit's fallback <see cref="IServiceProvider"/>.
        /// </summary>
        /// <param name="jsRuntimeMode">One of the enumeration values that specifies how bUnit handles JavaScript calls that were not set up.</param>
        /// <remarks>
        /// Blocks on <see cref="TestSetupAsync(JSRuntimeMode)"/>.
        /// </remarks>
        public void TestSetup(JSRuntimeMode jsRuntimeMode) =>
            TestSetupAsync(jsRuntimeMode).GetAwaiter().GetResult();

        /// <summary>
        /// Asynchronously creates the <see cref="BunitContext"/> in <see cref="JSRuntimeMode.Loose"/> mode, starts the test host, and registers the host as bUnit's fallback <see cref="IServiceProvider"/>.
        /// </summary>
        /// <returns>
        /// A task that completes when the bUnit context and test host are ready.
        /// </returns>
        /// <remarks>
        /// Call it from an <c>async Task</c> <c>[TestInitialize]</c> method in MSTest or <c>[SetUp]</c> method in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public override Task TestSetupAsync() => TestSetupAsync(JSRuntimeMode.Loose);

        /// <summary>
        /// Asynchronously creates the <see cref="BunitContext"/> with the specified JavaScript interop mode, starts the test host, and registers the host as bUnit's fallback <see cref="IServiceProvider"/>.
        /// </summary>
        /// <param name="jsRuntimeMode">One of the enumeration values that specifies how bUnit handles JavaScript calls that were not set up.</param>
        /// <returns>
        /// A task that completes when the bUnit context and test host are ready.
        /// </returns>
        /// <remarks>
        /// Any context left from a previous test is disposed first.
        /// </remarks>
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
        /// Stops the test host and disposes the <see cref="BunitContext"/>.
        /// </summary>
        /// <remarks>
        /// Blocks on <see cref="TestTearDownAsync"/>. Call it from <c>[TestCleanup]</c> in MSTest or <c>[TearDown]</c> in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public override void TestTearDown() => TestTearDownAsync().GetAwaiter().GetResult();

        /// <summary>
        /// Asynchronously stops the test host and disposes the <see cref="BunitContext"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous teardown.
        /// </returns>
        /// <remarks>
        /// Call it from an <c>async Task</c> <c>[TestCleanup]</c> method in MSTest or <c>[TearDown]</c> method in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public override async Task TestTearDownAsync()
        {
            await base.TestTearDownAsync().ConfigureAwait(false);
            await DisposeBunitContextAsync().ConfigureAwait(false);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Releases the <see cref="BunitContext"/> and then the test host.
        /// </summary>
        /// <param name="disposing"><see langword="true"/> to release both managed and unmanaged resources; <see langword="false"/> to release only unmanaged resources.</param>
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
        /// Asynchronously releases the <see cref="BunitContext"/> and then the test host.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous dispose.
        /// </returns>
        protected override async ValueTask DisposeAsyncCore()
        {
            await DisposeBunitContextAsync().ConfigureAwait(false);
            await base.DisposeAsyncCore().ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously disposes the current <see cref="BunitContext"/>, if one exists, and clears the per-test state.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous dispose.
        /// </returns>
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
        /// Drains the bUnit renderer's dispatcher, so <see cref="NavigationHistory"/> includes a navigation that was just issued.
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
        /// Gets the current <see cref="BunitContext"/>, or throws an exception when <see cref="TestSetupAsync()"/> has not run.
        /// </summary>
        /// <returns>
        /// The current bUnit context.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The bUnit context has not been created.
        /// </exception>
        private BunitContext RequireBunitContext()
        {
            if (BUnitTestContext is null)
            {
                throw new InvalidOperationException($"Call {nameof(TestSetupAsync)} before using bUnit helpers.");
            }

            return BUnitTestContext;
        }

        /// <summary>
        /// Gets the bUnit <see cref="IJSRuntime"/>, or throws an exception when <see cref="TestSetupAsync()"/> has not run.
        /// </summary>
        /// <returns>
        /// The JavaScript runtime of the current <see cref="BunitContext"/>.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The bUnit context has not been created.
        /// </exception>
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
        /// Provides a <see cref="TimeProvider"/> that forwards to a replaceable inner clock, so tests can swap the clock after setup. This class cannot be inherited.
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
