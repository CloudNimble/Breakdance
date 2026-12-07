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
    /// Stock WebAssembly (exception handling on) fails fast on Starling.
    /// The EH-off Client is covered by <c>WebAssembly_EhOff_TypeaheadSelectsApple</c>.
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
        /// Starling cannot start the stock .NET WASM runtime: Wasmtime has no exception handling.
        /// </summary>
        [TestMethod]
        public async Task WebAssembly_ReportsMissingExceptionHandling()
        {
            await FluentActions.Awaiting(() => TestSetupAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*WASM exception handling*");
        }

        #endregion

    }

}
