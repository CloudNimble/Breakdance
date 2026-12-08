using CloudNimble.Breakdance.AspNetCore;
using CloudNimble.Breakdance.Blazor;
using CloudNimble.Breakdance.Blazor.Components;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Net;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor
{

    /// <summary>
    /// Tests <see cref="BlazorWebAppBreakdanceTestBase"/> against a WebApplication + TestServer Razor Components pipeline.
    /// </summary>
    [TestClass]
    public class BlazorWebAppBreakdanceTestBaseTests
    {

        #region Public Methods

        /// <summary>
        /// <see cref="BlazorWebAppBreakdanceTestBase.AddRazorComponents{TRoot}"/> plus
        /// <see cref="BlazorWebAppBreakdanceTestBase.TestSetup()"/> must serve the root page over HTTP.
        /// </summary>
        [TestMethod]
        public async Task AddRazorComponents_ServesTheRootPage()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();
            sut.TestSetup();

            using var client = sut.GetPageClient();
            var response = await client.GetAsync("/");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var html = await response.Content.ReadAsStringAsync();
            html.Should().Contain("Breakdance Web App");
        }

        /// <summary>
        /// The generic constructor must call <see cref="BlazorWebAppBreakdanceTestBase.AddRazorComponents{TRoot}"/> so
        /// <see cref="BlazorWebAppBreakdanceTestBase.TestSetup()"/> can build the server.
        /// </summary>
        [TestMethod]
        public void GenericConstructor_ConfiguresTheHost()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();
            sut.TestServer.Should().BeNull();

            sut.TestSetup();

            sut.TestServer.Should().NotBeNull();
            sut.GetService<IConfiguration>().Should().NotBeNull();
            sut.BUnitTestContext.Should().NotBeNull();
        }

        /// <summary>
        /// Components rendered through the web-app base must resolve services registered on the TestServer.
        /// </summary>
        [TestMethod]
        public void Render_UsesTestServerServicesAsFallback()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();
            sut.ConfigureHost += builder => builder.Services.AddSingleton<DummyService>();
            sut.TestSetup();

            var cut = sut.Render<RendererInfoComponent>();

            cut.Markup.Should().Be("interactive");
            sut.GetService<DummyService>().Should().NotBeNull();
        }

        /// <summary>
        /// <see cref="BlazorWebAppBreakdanceTestBase.GetPageClient"/> must target the site root, not the Web API route prefix.
        /// </summary>
        [TestMethod]
        public void GetPageClient_UsesSiteRoot_NotTheApiPrefix()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();
            sut.TestSetup();

            using var pages = sut.GetPageClient();
            using var api = sut.GetHttpClient();

            pages.BaseAddress.Should().Be(new Uri(WebApiConstants.Localhost));
            api.BaseAddress.Should().Be(new Uri(WebApiConstants.Localhost + WebApiConstants.RoutePrefix));
        }

        /// <summary>
        /// <see cref="BlazorWebAppBreakdanceTestBase.GetPageClient"/> must throw before the server is built.
        /// </summary>
        [TestMethod]
        public void GetPageClient_BeforeSetup_Throws()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();

            Action act = () => sut.GetPageClient();

            act.Should().Throw<InvalidOperationException>();
        }

        /// <summary>
        /// <see cref="BlazorWebAppBreakdanceTestBase.Render{TComponent}()"/> must throw before setup.
        /// </summary>
        [TestMethod]
        public void Render_BeforeSetup_Throws()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();

            Action act = () => sut.Render<RendererInfoComponent>();

            act.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
        }

        /// <summary>
        /// The parameter-builder render overload must work against the TestServer-backed bUnit context.
        /// </summary>
        [TestMethod]
        public void Render_WithParameterBuilder_RendersTheComponent()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();
            sut.TestSetup();

            var cut = sut.Render<RendererInfoComponent>(_ => { });

            cut.Markup.Should().Be("interactive");
            sut.Render<RendererInfoComponent>().Markup.Should().Be("interactive");
        }

        /// <summary>
        /// <see cref="BlazorWebAppBreakdanceTestBase.TestTearDown()"/> must dispose the bUnit context.
        /// </summary>
        [TestMethod]
        public void TestTearDown_ClearsBunitContext()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();
            sut.TestSetup();
            sut.BUnitTestContext.Should().NotBeNull();

            sut.TestTearDown();

            sut.BUnitTestContext.Should().BeNull();
        }

        /// <summary>
        /// <see cref="ServerRazorComponentsBuilderExtensions.AddInteractiveServerComponents"/> must register
        /// <see cref="CircuitOptions"/> and still serve the root page over HTTP.
        /// </summary>
        [TestMethod]
        public async Task AddRazorComponents_InteractiveServer_RegistersCircuitServicesAndServesThePage()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase();
            sut.AddRazorComponents<WebAppHome>(
                configureComponents: components => components.AddInteractiveServerComponents(options =>
                {
                    options.DisconnectedCircuitMaxRetained = 7;
                }),
                configureApp: app =>
                {
                    app.UseAntiforgery();
                    app.MapRazorComponents<WebAppHome>().AddInteractiveServerRenderMode();
                });
            sut.TestSetup();

            sut.GetService<IOptions<CircuitOptions>>().Should().NotBeNull();
            sut.GetService<IOptions<CircuitOptions>>().Value.DisconnectedCircuitMaxRetained.Should().Be(7);

            using var client = sut.GetPageClient();
            var response = await client.GetAsync("/");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync()).Should().Contain("Breakdance Web App");
        }

        /// <summary>
        /// Extra service and component configuration delegates must run when provided.
        /// </summary>
        [TestMethod]
        public void AddRazorComponents_InvokesConfigurationDelegates()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase();
            var servicesConfigured = false;
            var componentsConfigured = false;
            sut.AddRazorComponents<WebAppHome>(
                configureComponents: _ => componentsConfigured = true,
                configureServices: _ => servicesConfigured = true);
            sut.TestSetup();

            servicesConfigured.Should().BeTrue();
            componentsConfigured.Should().BeTrue();
            sut.TestServer.Should().NotBeNull();
        }

        /// <summary>
        /// A custom application pipeline must still be able to map Razor Components.
        /// </summary>
        [TestMethod]
        public async Task AddRazorComponents_CustomAppPipeline_ServesTheRootPage()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase();
            sut.AddRazorComponents<WebAppHome>(configureApp: app =>
            {
                app.UseAntiforgery();
                app.MapRazorComponents<WebAppHome>();
            });
            sut.TestSetup();

            using var client = sut.GetPageClient();
            var html = await client.GetStringAsync("/");
            html.Should().Contain("Breakdance Web App");
        }

        /// <summary>
        /// <see cref="BlazorWebAppBreakdanceTestBase.TestTearDownAsync"/> must dispose the bUnit context.
        /// </summary>
        [TestMethod]
        public async Task TestTearDownAsync_ClearsBunitContext()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();
            await sut.TestSetupAsync();

            await sut.TestTearDownAsync();

            sut.BUnitTestContext.Should().BeNull();
        }

        /// <summary>
        /// Teardown with no prior setup must be a no-op.
        /// </summary>
        [TestMethod]
        public void TestTearDown_WithoutSetup_DoesNotThrow()
        {
            using var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();

            Action act = sut.TestTearDown;

            act.Should().NotThrow();
        }

        /// <summary>
        /// <see cref="System.IAsyncDisposable.DisposeAsync"/> must dispose the bUnit context.
        /// </summary>
        [TestMethod]
        public async Task DisposeAsync_DisposesBunitContext()
        {
            var sut = new BlazorWebAppBreakdanceTestBase<WebAppHome>();
            await sut.TestSetupAsync();

            await sut.DisposeAsync();

            sut.BUnitTestContext.Should().BeNull();
        }

        #endregion

    }

    /// <summary>
    /// Exercises <see cref="BlazorWebAppBreakdanceTestBase{TRoot}"/> the way a vendor test class inherits it.
    /// </summary>
    [TestClass]
    public class BlazorWebAppBreakdanceTestBase_InheritedTests : BlazorWebAppBreakdanceTestBase<WebAppHome>
    {

        #region Public Methods

        /// <summary>
        /// Builds the TestServer for each test.
        /// </summary>
        [TestInitialize]
        public void Setup() => TestSetup();

        /// <summary>
        /// Disposes the TestServer after each test.
        /// </summary>
        [TestCleanup]
        public void TearDown() => TestTearDown();

        /// <summary>
        /// An inherited test class must be able to GET the mapped root page.
        /// </summary>
        [TestMethod]
        public async Task InheritedClass_GetPageClient_ServesHome()
        {
            using var client = GetPageClient();
            var html = await client.GetStringAsync("/");
            html.Should().Contain("Breakdance Web App");
        }

        /// <summary>
        /// An inherited test class must be able to render a component against the TestServer DI container.
        /// </summary>
        [TestMethod]
        public void InheritedClass_Render_UsesTheBunitContext()
        {
            var cut = Render<RendererInfoComponent>();
            cut.Markup.Should().Be("interactive");
        }

        #endregion

    }

}
