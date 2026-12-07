using CloudNimble.Breakdance.Assemblies;
using Flurl;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.AspNetCore
{

    /// <summary>
    /// Provides a base for ASP.NET Core API tests that maintains an in-memory <see cref="TestServer"/> with its own configuration and dependency injection container.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class OrdersApiTests : AspNetCoreBreakdanceTestBase
    /// {
    ///     [TestInitialize]
    ///     public void Setup()
    ///     {
    ///         AddApis();
    ///         TestSetup();
    ///     }
    ///
    ///     [TestMethod]
    ///     public async Task GetOrders_ReturnsOk()
    ///     {
    ///         var client = GetHttpClient();
    ///         var response = await client.GetAsync("orders");
    ///         response.IsSuccessStatusCode.Should().BeTrue();
    ///     }
    /// }
    /// </code>
    /// </example>
    public class AspNetCoreBreakdanceTestBase : BreakdanceTestBase
    {

        #region Properties

        /// <summary>
        /// Gets the in-memory server that handles requests for the test.
        /// </summary>
        /// <value>
        /// The <see cref="TestServer"/> built from <see cref="TestHostBuilder"/>, or <see langword="null"/> until the test environment is set up.
        /// </value>
        public TestServer TestServer { get; internal set; }

        /// <summary>
        /// Gets the host builder, configured for web hosting, that produces the <see cref="TestServer"/>.
        /// </summary>
        /// <value>
        /// An <see cref="IHostBuilder"/> that hides the <see cref="BreakdanceTestBase.TestHostBuilder"/> of the base class.
        /// </value>
        public new IHostBuilder TestHostBuilder { get; internal set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="AspNetCoreBreakdanceTestBase"/> class.
        /// </summary>
        /// <remarks>
        /// The host is built with the generic <see cref="IHostBuilder"/> rather than the deprecated <c>WebHostBuilder</c>.
        /// </remarks>
        public AspNetCoreBreakdanceTestBase()
        {
            // Use the modern HostBuilder pattern instead of deprecated WebHost.CreateDefaultBuilder()
            TestHostBuilder = new HostBuilder();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds the minimum MVC services needed to route requests and invoke controllers to the <see cref="TestHostBuilder"/>.
        /// </summary>
        /// <param name="options">A delegate that configures the <see cref="MvcOptions"/>, or <see langword="null"/> to use the defaults.</param>
        /// <param name="app">A delegate that configures the request pipeline, or <see langword="null"/> to use routing and map controllers.</param>
        /// <remarks>
        /// Calls <c>MvcCoreServiceCollectionExtensions.AddMvcCore(IServiceCollection)</c> on the <see cref="IServiceCollection"/>. According to the
        /// Microsoft docs, it registers the minimum set of services needed to route requests and invoke controllers, and no application is
        /// expected to meet its requirements with that call alone: more configuration through <c>IMvcCoreBuilder</c> is required. Register
        /// those services on <see cref="TestHostBuilder"/> yourself, or use <see cref="AddApis"/> instead.
        /// </remarks>
        public void AddMinimalMvc(Action<MvcOptions> options = default, Action<IApplicationBuilder> app = default)
        {
            TestHostBuilder.ConfigureServices(services => {
                services.AddMvcCore(options ?? (mvcOptions => { }));
            })
            .Configure(app ?? ((IApplicationBuilder appBuilder) => {
                appBuilder.UseRouting();
                appBuilder.UseEndpoints(endpoints => endpoints.MapControllers());
            }));
        }

        /// <summary>
        /// Adds the services for API controllers to the <see cref="TestHostBuilder"/>.
        /// </summary>
        /// <param name="options">A delegate that configures the <see cref="MvcOptions"/>, or <see langword="null"/> to use the defaults.</param>
        /// <param name="app">A delegate that configures the request pipeline, or <see langword="null"/> to use routing and map controllers.</param>
        /// <remarks>
        /// Calls <c>AddControllers()</c> on the <see cref="IServiceCollection"/>. According to the Microsoft docs, it combines the effects of
        /// <c>MvcCoreServiceCollectionExtensions.AddMvcCore(IServiceCollection)</c>,
        /// <c>MvcApiExplorerMvcCoreBuilderExtensions.AddApiExplorer(IMvcCoreBuilder)</c>,
        /// <c>MvcCoreMvcCoreBuilderExtensions.AddAuthorization(IMvcCoreBuilder)</c>,
        /// <c>MvcCorsMvcCoreBuilderExtensions.AddCors(IMvcCoreBuilder)</c>,
        /// <c>MvcDataAnnotationsMvcCoreBuilderExtensions.AddDataAnnotations(IMvcCoreBuilder)</c>,
        /// and <c>MvcCoreMvcCoreBuilderExtensions.AddFormatterMappings(IMvcCoreBuilder)</c>.
        /// </remarks>
        public void AddApis(Action<MvcOptions> options = default, Action<IApplicationBuilder> app = default)
        {
            TestHostBuilder.ConfigureServices(services => {
                services.AddControllers(options ?? (mvcoptions => { }));
            })
            .Configure(app ?? ((IApplicationBuilder appBuilder) => {
                appBuilder.UseRouting();
                appBuilder.UseEndpoints(endpoints => endpoints.MapControllers());
            }));
        }

        /// <summary>
        /// Adds the services for controllers and Razor views to the <see cref="TestHostBuilder"/>.
        /// </summary>
        /// <param name="options">A delegate that configures the <see cref="MvcOptions"/>, or <see langword="null"/> to use the defaults.</param>
        /// <param name="app">A delegate that configures the request pipeline, or <see langword="null"/> to use routing and map controllers.</param>
        /// <remarks>
        /// Calls <c>AddControllersWithViews()</c> on the <see cref="IServiceCollection"/>. According to the Microsoft docs, it combines the effects of
        /// <c>MvcCoreServiceCollectionExtensions.AddMvcCore(IServiceCollection)</c>,
        /// <c>MvcApiExplorerMvcCoreBuilderExtensions.AddApiExplorer(IMvcCoreBuilder)</c>,
        /// <c>MvcCoreMvcCoreBuilderExtensions.AddAuthorization(IMvcCoreBuilder)</c>,
        /// <c>MvcCorsMvcCoreBuilderExtensions.AddCors(IMvcCoreBuilder)</c>,
        /// <c>MvcDataAnnotationsMvcCoreBuilderExtensions.AddDataAnnotations(IMvcCoreBuilder)</c>,
        /// <c>MvcCoreMvcCoreBuilderExtensions.AddFormatterMappings(IMvcCoreBuilder)</c>,
        /// <c>TagHelperServicesExtensions.AddCacheTagHelper(IMvcCoreBuilder)</c>,
        /// <c>MvcViewFeaturesMvcCoreBuilderExtensions.AddViews(IMvcCoreBuilder)</c>,
        /// and <c>MvcRazorMvcCoreBuilderExtensions.AddRazorViewEngine(IMvcCoreBuilder)</c>.
        /// </remarks>
        public void AddViews(Action<MvcOptions> options = default, Action<IApplicationBuilder> app = default)
        {
            TestHostBuilder.ConfigureServices(services => {
                services.AddControllersWithViews(options ?? (mvcOptions => { }));
            })
            .Configure(app ?? ((IApplicationBuilder appBuilder) => {
                appBuilder.UseRouting();
                appBuilder.UseEndpoints(endpoints => endpoints.MapControllers());
            }));
        }

        /// <summary>
        /// Adds the services for Razor Pages to the <see cref="TestHostBuilder"/>.
        /// </summary>
        /// <param name="options">A delegate that configures the <see cref="RazorPagesOptions"/>, or <see langword="null"/> to use the defaults.</param>
        /// <param name="app">A delegate that configures the request pipeline, or <see langword="null"/> to use routing and map controllers.</param>
        /// <remarks>
        /// Calls <c>AddRazorPages()</c> on the <see cref="IServiceCollection"/>. According to the Microsoft docs, it combines the effects of
        /// <c>MvcCoreServiceCollectionExtensions.AddMvcCore(IServiceCollection)</c>,
        /// <c>MvcCoreMvcCoreBuilderExtensions.AddAuthorization(IMvcCoreBuilder)</c>,
        /// <c>MvcDataAnnotationsMvcCoreBuilderExtensions.AddDataAnnotations(IMvcCoreBuilder)</c>,
        /// <c>TagHelperServicesExtensions.AddCacheTagHelper(IMvcCoreBuilder)</c>,
        /// and <c>MvcRazorPagesMvcCoreBuilderExtensions.AddRazorPages(IMvcCoreBuilder)</c>.
        /// </remarks>
        public void AddRazorPages(Action<RazorPagesOptions> options = default, Action<IApplicationBuilder> app = default)
        {
            TestHostBuilder.ConfigureServices(services => {
                services.AddRazorPages(options ?? (razorOptions => { }));
            })
            .Configure(app ?? ((IApplicationBuilder appBuilder) => {
                appBuilder.UseRouting();
                appBuilder.UseEndpoints(endpoints => endpoints.MapControllers());
            }));
        }

        /// <summary>
        /// Creates an <see cref="HttpClient"/> from the <see cref="TestServer"/> with its <see cref="HttpClient.BaseAddress"/> set to the route prefix.
        /// </summary>
        /// <param name="routePrefix">The path appended to <see cref="WebApiConstants.Localhost"/> to form the base address. The default is <see cref="WebApiConstants.RoutePrefix"/>.</param>
        /// <returns>
        /// A client that sends its requests to the in-memory <see cref="TestServer"/>.
        /// </returns>
        public HttpClient GetHttpClient(string routePrefix = WebApiConstants.RoutePrefix)
        {
            var client = TestServer.CreateClient();
            client.BaseAddress = new Uri(Url.Combine(WebApiConstants.Localhost, routePrefix));
            return client;
        }

        /// <summary>
        /// Creates an <see cref="HttpClient"/> from the <see cref="TestServer"/> that sends the specified authorization header with every request.
        /// </summary>
        /// <param name="authHeader">The authorization header to set on <see cref="HttpRequestHeaders.Authorization"/>.</param>
        /// <param name="routePrefix">The path appended to <see cref="WebApiConstants.Localhost"/> to form the base address. The default is <see cref="WebApiConstants.RoutePrefix"/>.</param>
        /// <returns>
        /// A client that sends its requests, with the authorization header, to the in-memory <see cref="TestServer"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="authHeader"/> is <see langword="null"/>.
        /// </exception>
        public HttpClient GetHttpClient(AuthenticationHeaderValue authHeader, string routePrefix = WebApiConstants.RoutePrefix)
        {
            if (authHeader is null)
            {
                throw new ArgumentNullException(nameof(authHeader));
            }

            var client = GetHttpClient(routePrefix);
            client.DefaultRequestHeaders.Authorization = authHeader;
            return client;
        }

        /// <summary>
        /// Gets the service of type <typeparamref name="T"/> from the <see cref="TestServer"/>, falling back to the base container.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <returns>
        /// The registered service, or <see langword="null"/> if neither container registers one.
        /// </returns>
        public override T GetService<T>() where T : class => TestServer?.Services.GetService<T>() ?? base.GetService<T>();

        /// <summary>
        /// Gets all services of type <typeparamref name="T"/> from the <see cref="TestServer"/>, falling back to the base container.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <returns>
        /// The registered services of type <typeparamref name="T"/>.
        /// </returns>
        public override IEnumerable<T> GetServices<T>() where T : class => TestServer?.Services.GetServices<T>() ?? base.GetServices<T>();

        /// <summary>
        /// Gets the keyed service of type <typeparamref name="T"/> from the <see cref="TestServer"/>, falling back to the base container.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <param name="key">The key the service was registered with.</param>
        /// <returns>
        /// The registered service, or <see langword="null"/> if neither container registers one for <paramref name="key"/>.
        /// </returns>
        public override T GetKeyedService<T>(string key) where T : class => TestServer?.Services.GetKeyedService<T>(key) ?? base.GetKeyedService<T>(key);

        /// <summary>
        /// Gets all keyed services of type <typeparamref name="T"/> from the <see cref="TestServer"/>, falling back to the base container.
        /// </summary>
        /// <typeparam name="T">The type of service to get.</typeparam>
        /// <param name="key">The key the services were registered with.</param>
        /// <returns>
        /// The services of type <typeparamref name="T"/> registered for <paramref name="key"/>.
        /// </returns>
        public override IEnumerable<T> GetKeyedServices<T>(string key)  where T : class => TestServer?.Services.GetKeyedServices<T>(key) ?? base.GetKeyedServices<T>(key);

        /// <summary>
        /// Sets up the environment for a test assembly and starts the <see cref="TestServer"/>.
        /// </summary>
        /// <remarks>
        /// Call it from <c>[AssemblyInitialize]</c> in MSTest or <c>[OneTimeSetUp]</c> in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public override void AssemblySetup() => AssemblySetupAsync().GetAwaiter().GetResult();

        /// <summary>
        /// Asynchronously sets up the environment for a test assembly and starts the <see cref="TestServer"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous setup.
        /// </returns>
        /// <remarks>
        /// Call it from <c>[AssemblyInitialize]</c> in MSTest or <c>[OneTimeSetUp]</c> in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public async override Task AssemblySetupAsync()
        {
            await base.AssemblySetupAsync().ConfigureAwait(false);
            await EnsureTestServerAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Sets up the environment for a test and starts the <see cref="TestServer"/>.
        /// </summary>
        /// <remarks>
        /// Call it from <c>[TestInitialize]</c> in MSTest or <c>[SetUp]</c> in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public override void TestSetup() => TestSetupAsync().GetAwaiter().GetResult();

        /// <summary>
        /// Asynchronously sets up the environment for a test and starts the <see cref="TestServer"/>.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous setup.
        /// </returns>
        /// <remarks>
        /// Call it from <c>[TestInitialize]</c> in MSTest or <c>[SetUp]</c> in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public async override Task TestSetupAsync()
        {
            await base.TestSetupAsync().ConfigureAwait(false);
            await EnsureTestServerAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Cleans up the environment after a test and disposes the <see cref="TestServer"/>.
        /// </summary>
        /// <remarks>
        /// Call it from <c>[TestCleanup]</c> in MSTest or <c>[TearDown]</c> in NUnit. For xUnit, see
        /// <see href="https://xunit.net/docs/shared-context">shared context between tests</see>.
        /// </remarks>
        public override void TestTearDown()
        {
            base.TestTearDown();
            TestServer?.Dispose();
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Builds and starts the host and assigns its <see cref="TestServer"/>, if that has not happened yet.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestHostBuilder"/> has no web application configured.
        /// </exception>
        /// <remarks>
        /// This API is obsolete. Use <see cref="EnsureTestServerAsync"/> instead.
        /// It builds the host from the <see cref="IHostBuilder"/>, starts it, and takes the <see cref="TestServer"/> from the host's services.
        /// </remarks>
        [Obsolete("Please use EnsureTestServerAsync instead.", false)]
        internal void EnsureTestServer()
        {
            EnsureTestServerAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Asynchronously builds and starts the host and assigns its <see cref="TestServer"/>, if that has not happened yet.
        /// </summary>
        /// <returns>
        /// A task that represents the asynchronous start.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="TestHostBuilder"/> has no web application configured. This exception is stored into the returned task.
        /// </exception>
        /// <remarks>
        /// It builds the host from the <see cref="IHostBuilder"/>, starts it, and takes the <see cref="TestServer"/> from the host's services.
        /// Configure the host first with <see cref="AddMinimalMvc"/>, <see cref="AddApis"/>, <see cref="AddViews"/>, <see cref="AddRazorPages"/>,
        /// or directly on <see cref="TestHostBuilder"/>.
        /// </remarks>
        internal async Task EnsureTestServerAsync()
        {
            if (TestServer is null)
            {
                try
                {
                    // Configure the host to use TestServer
                    TestHostBuilder.ConfigureWebHost(webBuilder =>
                    {
                        webBuilder.UseTestServer();
                    });

                    // Build and start the host
                    var host = TestHostBuilder.Build();
                    await host.StartAsync();

                    // Get the TestServer from the host services
                    TestServer = host.GetTestServer();
                }
                catch (InvalidOperationException iox)
                {
                    throw new InvalidOperationException("You must specify a configuration before calling EnsureTestServer. Please use one of the helper methods such as AddMinimalMvc() or provide your own configuration directly on the TestHostBuilder.", iox);
                }
            }
        }

        #endregion

    }

}
