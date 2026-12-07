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
    /// Provides a base for Blazor Web App tests that hosts Razor Components on a <see cref="WebApplication"/> backed by an in-memory
    /// <see cref="TestServer"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class HomeTests : BlazorWebAppBreakdanceTestBase&lt;WebAppHome&gt;
    /// {
    ///     [TestInitialize]
    ///     public void Setup() =&gt; TestSetup();
    ///
    ///     [TestCleanup]
    ///     public void TearDown() =&gt; TestTearDown();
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
    /// Call <see cref="AddRazorComponents{TRoot}"/>, or inherit <see cref="BlazorWebAppBreakdanceTestBase{TRoot}"/>, before <see cref="TestSetupAsync"/>.
    /// Setup builds a <see cref="WebApplication"/> whose <see cref="IWebHostBuilder"/> calls <c>UseTestServer</c>, maps Razor Components,
    /// and creates a <see cref="BunitContext"/> whose fallback service provider is the server's container.
    /// <see cref="GetPageClient"/> sends HTTP requests that static server-side rendering answers.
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
        /// Gets or sets the application name used when the host is built.
        /// </summary>
        /// <value>
        /// The <see cref="WebApplicationOptions.ApplicationName"/>, or <see langword="null"/> to use the name of the test class's assembly.
        /// </value>
        /// <remarks>
        /// <see cref="AddRazorComponents{TRoot}"/> sets it to the name of the root component's assembly.
        /// </remarks>
        public string? ApplicationName { get; set; }

        /// <summary>
        /// Gets the bUnit context for the current test.
        /// </summary>
        /// <value>
        /// The <see cref="BunitContext"/>, or <see langword="null"/> before <see cref="TestSetupAsync()"/> and after teardown.
        /// </value>
        public BunitContext? BUnitTestContext { get; private set; }

        /// <summary>
        /// Gets or sets the delegate that configures the <see cref="WebApplication"/> after it is built and before it starts.
        /// </summary>
        /// <value>
        /// A delegate that adds middleware and maps endpoints, or <see langword="null"/> to leave the app unconfigured.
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
        /// Gets the in-memory server that hosts the app.
        /// </summary>
        /// <value>
        /// The <see cref="TestServer"/> after <see cref="TestSetupAsync"/>; otherwise, <see langword="null"/>.
        /// </value>
        public TestServer? TestServer { get; private set; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Registers Razor Components services and maps <typeparamref name="TRoot"/> as the Blazor Web App root.
        /// </summary>
        /// <typeparam name="TRoot">The root component, typically an <c>App</c> whose assembly contains the <c>@page</c> routes.</typeparam>
        /// <param name="configureComponents">A delegate that adds configuration such as interactive render modes, or <see langword="null"/> for none.</param>
        /// <param name="configureServices">A delegate that registers more services, or <see langword="null"/> for none.</param>
        /// <param name="configureApp">A delegate that replaces the default pipeline of antiforgery plus <c>MapRazorComponents</c>, or <see langword="null"/> to use the default.</param>
        /// <example>
        /// <code>
        /// AddRazorComponents&lt;App&gt;(
        ///     configureComponents: components =&gt; components.AddInteractiveServerComponents(),
        ///     configureServices: services =&gt; services.AddSingleton&lt;IWeatherService, FakeWeatherService&gt;());
        /// </code>
        /// </example>
        /// <remarks>
        /// Call it before <see cref="TestSetupAsync"/>. The host configuration is added to <see cref="ConfigureHost"/>; the pipeline replaces <see cref="ConfigureApp"/>.
        /// </remarks>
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
        /// Creates an <see cref="HttpClient"/> aimed at the site root, so page requests do not use the Web API route prefix.
        /// </summary>
        /// <returns>
        /// A client whose <see cref="HttpClient.BaseAddress"/> is <see cref="WebApiConstants.Localhost"/>.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync"/> has not built the server.
        /// </exception>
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
        /// <param name="routePrefix">The path appended to <see cref="WebApiConstants.Localhost"/> to form the base address. The default is <see cref="WebApiConstants.RoutePrefix"/>.</param>
        /// <returns>
        /// A client whose <see cref="HttpClient.BaseAddress"/> includes the route prefix.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync"/> has not built the server.
        /// </exception>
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
        /// Renders a component of type <typeparamref name="TComponent"/> in the current <see cref="BunitContext"/>, resolving services the context
        /// lacks from the server's container.
        /// </summary>
        /// <typeparam name="TComponent">The type of component to render.</typeparam>
        /// <returns>
        /// The rendered component.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestSetupAsync()"/> has not run.
        /// </exception>
        /// <remarks>
        /// Components see an interactive <c>Server</c> renderer through <see cref="ComponentBase.RendererInfo"/>.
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

        #endregion

        #region Private Methods

        /// <summary>
        /// Asynchronously disposes the current <see cref="BunitContext"/> and its service scope, if one exists.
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
            bunitScope?.Dispose();
            bunitScope = null;
            rendererInfoSet = false;
        }

        /// <summary>
        /// Sets an interactive <c>Server</c> <see cref="RendererInfo"/> the first time a component is rendered, unless one is already set.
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
        /// Asynchronously builds and starts a <see cref="WebApplication"/> on an in-memory server and sets <see cref="TestServer"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous start.
        /// </returns>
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
        /// Stops and disposes the <see cref="WebApplication"/>, blocking until it finishes, and clears <see cref="TestServer"/>.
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
        /// Asynchronously stops and disposes the <see cref="WebApplication"/> and clears <see cref="TestServer"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous stop.
        /// </returns>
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
