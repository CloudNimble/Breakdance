using Bunit;
using CloudNimble.Breakdance.AspNetCore;
using CloudNimble.Breakdance.Assemblies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor
{

    /// <summary>
    /// A base class for tests of Blazor Web Apps that hosts Razor Components on a
    /// <see cref="WebApplication"/> with <see cref="TestServer"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class HomeTests : BlazorWebAppBreakdanceTestBase&lt;WebAppHome&gt;
    /// {
    ///     [TestInitialize]
    ///     public void Setup() => TestSetup();
    ///
    ///     [TestCleanup]
    ///     public void TearDown() => TestTearDown();
    ///
    ///     [TestMethod]
    ///     public async Task Home_ReturnsHtml()
    ///     {
    ///         using var client = GetPageClient();
    ///         (await client.GetStringAsync("/")).Contains("Breakdance Web App");
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// Call <see cref="AddRazorComponents{TRoot}"/> (or inherit
    /// <see cref="BlazorWebAppBreakdanceTestBase{TRoot}"/>) before <see cref="TestSetupAsync"/>.
    /// Setup builds a <see cref="WebApplication"/> with <c>UseTestServer</c>, maps Razor Components,
    /// and creates a <see cref="BunitContext"/> whose fallback provider is the TestServer.
    /// <see cref="GetPageClient"/> issues HTTP requests against static SSR.
    /// </remarks>
    public class BlazorWebAppBreakdanceTestBase : BreakdanceTestBase
    {

        #region Fields

        private WebApplication? app;

        private IServiceScope? bunitScope;

        private bool rendererInfoSet;

        #endregion

        #region Properties

        /// <summary>
        /// The <see cref="WebApplicationOptions.ApplicationName"/> used when the host is built.
        /// Defaults to the test class assembly name.
        /// </summary>
        public string? ApplicationName { get; set; }

        /// <summary>
        /// The bUnit context for the currently executing test, or <see langword="null"/> before
        /// <see cref="TestSetupAsync()"/> and after teardown.
        /// </summary>
        public BunitContext? BUnitTestContext { get; private set; }

        /// <summary>
        /// Configures the <see cref="WebApplication"/> after it is built and before it starts.
        /// </summary>
        public Action<WebApplication>? ConfigureApp { get; set; }

        /// <summary>
        /// Configures the <see cref="WebApplicationBuilder"/> before the host is built.
        /// </summary>
        public Action<WebApplicationBuilder>? ConfigureHost { get; set; }

        /// <summary>
        /// The in-memory <see cref="TestServer"/> after <see cref="TestSetupAsync"/>.
        /// </summary>
        public TestServer? TestServer { get; private set; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds Razor Components services and maps <typeparamref name="TRoot"/> as the Blazor Web App root.
        /// </summary>
        /// <typeparam name="TRoot">The root component, typically an <c>App</c> with <c>@page</c> routes in its assembly.</typeparam>
        /// <param name="configureComponents">Optional extra configuration such as interactive render modes.</param>
        /// <param name="configureServices">Optional extra service registration.</param>
        /// <param name="configureApp">Optional replacement for the default antiforgery and endpoint pipeline.</param>
        public void AddRazorComponents<TRoot>(
            Action<IRazorComponentsBuilder>? configureComponents = null,
            Action<IServiceCollection>? configureServices = null,
            Action<WebApplication>? configureApp = null)
            where TRoot : IComponent
        {
            ApplicationName = typeof(TRoot).Assembly.GetName().Name;
            ConfigureHost += builder =>
            {
                var components = builder.Services.AddRazorComponents();
                configureComponents?.Invoke(components);
                configureServices?.Invoke(builder.Services);
            };
            ConfigureApp = configureApp ?? (application =>
            {
                application.UseAntiforgery();
                application.MapRazorComponents<TRoot>();
            });
        }

        /// <summary>
        /// Creates an <see cref="HttpClient"/> aimed at the site root so page requests do not use the Web API route prefix.
        /// </summary>
        /// <returns>A client whose <see cref="HttpClient.BaseAddress"/> is <see cref="WebApiConstants.Localhost"/>.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the TestServer has not been built yet.</exception>
        public HttpClient GetPageClient()
        {
            if (TestServer is null)
            {
                throw new InvalidOperationException($"Call {nameof(TestSetupAsync)} before {nameof(GetPageClient)}.");
            }

            var client = TestServer.CreateClient();
            client.BaseAddress = new Uri(WebApiConstants.Localhost);
            return client;
        }

        /// <summary>
        /// Creates an <see cref="HttpClient"/> aimed at the Web API route prefix.
        /// </summary>
        /// <param name="routePrefix">Path appended to <see cref="WebApiConstants.Localhost"/>. Defaults to <see cref="WebApiConstants.RoutePrefix"/>.</param>
        /// <returns>A client whose <see cref="HttpClient.BaseAddress"/> includes the route prefix.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the TestServer has not been built yet.</exception>
        public HttpClient GetHttpClient(string routePrefix = WebApiConstants.RoutePrefix)
        {
            if (TestServer is null)
            {
                throw new InvalidOperationException($"Call {nameof(TestSetupAsync)} before {nameof(GetHttpClient)}.");
            }

            var client = TestServer.CreateClient();
            client.BaseAddress = new Uri(WebApiConstants.Localhost + routePrefix);
            return client;
        }

        /// <inheritdoc />
        public override T GetKeyedService<T>(string key) where T : class =>
            TestServer?.Services.GetKeyedService<T>(key) ?? base.GetKeyedService<T>(key);

        /// <inheritdoc />
        public override IEnumerable<T> GetKeyedServices<T>(string key) where T : class =>
            TestServer?.Services.GetKeyedServices<T>(key) ?? base.GetKeyedServices<T>(key);

        /// <inheritdoc />
        public override T GetService<T>() where T : class =>
            TestServer?.Services.GetService<T>() ?? base.GetService<T>();

        /// <inheritdoc />
        public override IEnumerable<T> GetServices<T>() where T : class =>
            TestServer?.Services.GetServices<T>() ?? base.GetServices<T>();

        /// <summary>
        /// Renders a component of type <typeparamref name="TComponent"/> inside the current <see cref="BunitContext"/>,
        /// using the TestServer as bUnit's fallback <see cref="IServiceProvider"/>.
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

        /// <inheritdoc />
        public override async Task TestSetupAsync()
        {
            if (app is null)
            {
                await StartHostAsync().ConfigureAwait(false);
            }

            await DisposeBunitContextAsync().ConfigureAwait(false);
            BUnitTestContext = new BunitContext();
            ArgumentNullException.ThrowIfNull(TestServer);
            bunitScope = TestServer.Services.CreateScope();
            BUnitTestContext.Services.AddFallbackServiceProvider(bunitScope.ServiceProvider);
        }

        /// <inheritdoc />
        public override void TestTearDown()
        {
            BUnitTestContext?.Dispose();
            BUnitTestContext = null;
            bunitScope?.Dispose();
            bunitScope = null;
            rendererInfoSet = false;
            StopHost();
        }

        /// <inheritdoc />
        public override async Task TestTearDownAsync()
        {
            await DisposeBunitContextAsync().ConfigureAwait(false);
            await StopHostAsync().ConfigureAwait(false);
        }

        #endregion

        #region Protected Methods

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                BUnitTestContext?.Dispose();
                BUnitTestContext = null;
                bunitScope?.Dispose();
                bunitScope = null;
                StopHost();
            }

            base.Dispose(disposing);
        }

        /// <inheritdoc />
        protected override async ValueTask DisposeAsyncCore()
        {
            await DisposeBunitContextAsync().ConfigureAwait(false);
            await StopHostAsync().ConfigureAwait(false);
            await base.DisposeAsyncCore().ConfigureAwait(false);
        }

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

        #endregion

        #region Private Methods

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
            bunitScope?.Dispose();
            bunitScope = null;
            rendererInfoSet = false;
        }

        /// <summary>
        /// Sets an interactive Server <see cref="RendererInfo"/> the first time a component is rendered, unless already set.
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
        /// Builds and starts a <see cref="WebApplication"/> with <see cref="TestServer"/>.
        /// </summary>
        private async Task StartHostAsync()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = ApplicationName ?? GetType().Assembly.GetName().Name,
                EnvironmentName = Environments.Development
            });
            builder.WebHost.UseTestServer();
            OnConfiguringHost(builder);

            app = builder.Build();
            OnConfiguringApp(app);
            await app.StartAsync().ConfigureAwait(false);
            TestServer = app.GetTestServer();
        }

        /// <summary>
        /// Stops the <see cref="WebApplication"/> synchronously.
        /// </summary>
        private void StopHost()
        {
            if (app is not null)
            {
                app.StopAsync().GetAwaiter().GetResult();
                app.DisposeAsync().AsTask().GetAwaiter().GetResult();
                app = null;
            }

            TestServer = null;
        }

        /// <summary>
        /// Stops the <see cref="WebApplication"/>.
        /// </summary>
        private async Task StopHostAsync()
        {
            if (app is not null)
            {
                await app.StopAsync().ConfigureAwait(false);
                await app.DisposeAsync().ConfigureAwait(false);
                app = null;
            }

            TestServer = null;
        }

        #endregion

    }

}
