using CloudNimble.Breakdance.Blazor.Headless;
using CloudNimble.Breakdance.Tests.Blazor.Headless.Client;
using CloudNimble.Breakdance.Tests.Blazor.Headless.Components;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// <see cref="BlazorHeadlessBreakdanceTestBase.UseClientAssembly{TClient}"/> wiring.
    /// </summary>
    [TestClass]
    public class BlazorHeadlessBreakdanceTestBaseModeTests
    {

        #region Public Methods

        /// <summary>
        /// WebAssembly and Auto require a Client assembly.
        /// </summary>
        [TestMethod]
        public async Task TestSetupAsync_WebAssemblyWithoutClient_Throws()
        {
            using var sut = new BlazorHeadlessBreakdanceTestBase<App>();
            sut.Mode = InteractiveMode.WebAssembly;
            await FluentActions.Awaiting(() => sut.TestSetupAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*UseClientAssembly*");
        }

        /// <summary>
        /// Auto without a Client assembly must fail first.
        /// </summary>
        [TestMethod]
        public async Task TestSetupAsync_AutoWithoutClient_Throws()
        {
            using var sut = new BlazorHeadlessBreakdanceTestBase<App>();
            sut.Mode = InteractiveMode.Auto;
            await FluentActions.Awaiting(() => sut.TestSetupAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*UseClientAssembly*");
        }

        /// <summary>
        /// Interactive Server never loads WebAssembly, so waiting for it must fail at once and say how to arm it.
        /// </summary>
        [TestMethod]
        public async Task WaitForWebAssemblyReadyAsync_InServerMode_Throws()
        {
            using var sut = new BlazorHeadlessBreakdanceTestBase<App>();
            await FluentActions.Awaiting(() => sut.WaitForWebAssemblyReadyAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*Server never loads WebAssembly*UseClientAssembly*");
        }

        /// <summary>
        /// <see cref="BlazorHeadlessBreakdanceTestBase.UseClientAssembly{TClient}"/> sets mode and the Client marker.
        /// </summary>
        [TestMethod]
        public void UseClientAssembly_SetsMode()
        {
            using var sut = new BlazorHeadlessBreakdanceTestBase<WasmApp>();
            sut.UseClientAssembly<Client._Imports>(InteractiveMode.Auto);
            sut.Mode.Should().Be(InteractiveMode.Auto);
            sut.HeadlessOptions.RootRenderMode.Should().Be(Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto);
        }

        #endregion

    }

    /// <summary>
    /// Auto cold visit uses a Server circuit (WASM cannot boot on Starling yet).
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BlazorHeadlessAutoTests : BlazorHeadlessBreakdanceTestBase<WasmApp>
    {

        #region Constructors

        /// <summary>
        /// Arms Auto against the Client assembly.
        /// </summary>
        public BlazorHeadlessAutoTests()
        {
            UseClientAssembly<Client._Imports>(InteractiveMode.Auto);
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Starts Kestrel and waits until Auto is interactive.
        /// </summary>
        [TestInitialize]
        public Task SetupAsync() => TestSetupAsync();

        /// <summary>
        /// Stops the host and page session.
        /// </summary>
        [TestCleanup]
        public Task TearDownAsync() => TestTearDownAsync();

        /// <summary>
        /// A cold Auto visit opens a Server circuit and drives the typeahead.
        /// </summary>
        [TestMethod]
        public async Task Auto_ColdVisit_UsesServerCircuit()
        {
            Circuit.ShouldHaveOpened();
            (await ReadRendererAsync()).Should().Contain("Server");
            await TypeAsync("input[role='combobox']", "ap");
            await ShouldSeeAsync("[data-option='Apple']");
            await ClickAsync("[data-option='Apple']");
            await ShouldSeeAsync("[data-selected]", containing: "Apple");
        }

        #endregion

    }

    /// <summary>
    /// Stock WebAssembly (exception handling on) boots and runs in Starling 0.6 and later.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BlazorHeadlessWebAssemblyTests : BlazorHeadlessBreakdanceTestBase<WasmApp>
    {

        #region Constructors

        /// <summary>
        /// Arms WebAssembly against the stock (EH-on) Client assembly.
        /// </summary>
        public BlazorHeadlessWebAssemblyTests()
        {
            UseClientAssembly<Client._Imports>(InteractiveMode.WebAssembly);
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Starts Kestrel and waits until WebAssembly is interactive.
        /// </summary>
        [TestInitialize]
        public Task SetupAsync() => TestSetupAsync();

        /// <summary>
        /// Stops the host and page session.
        /// </summary>
        [TestCleanup]
        public Task TearDownAsync() => TestTearDownAsync();

        /// <summary>
        /// On a page that already runs on WebAssembly, the wait has nothing to download and returns.
        /// </summary>
        [TestMethod]
        public async Task WaitForWebAssemblyReadyAsync_OnAWebAssemblyPage_ReturnsWithThePageInteractive()
        {
            await WaitForWebAssemblyReadyAsync();

            (await ReadRendererAsync()).Should().Contain("WebAssembly");
        }

        /// <summary>
        /// A stock Client, built with WebAssembly exception handling on, becomes interactive and drives the typeahead.
        /// </summary>
        [TestMethod]
        public async Task WebAssembly_Stock_TypeaheadSelectsApple()
        {
            var renderer = await QueryAsync("[data-renderer][data-interactive='true']");
            renderer.Should().ContainSingle();
            renderer[0].Text.Should().Contain("WebAssembly");
            await TypeAsync("input[role='combobox']", "ap");
            await ShouldSeeAsync("[data-option='Apple']");
            await ClickAsync("[data-option='Apple']");
            await ShouldSeeAsync("[data-selected]", containing: "Apple");
        }

        #endregion

    }

}
