using CloudNimble.Breakdance.Blazor.Headless;
using CloudNimble.Breakdance.Tests.Blazor.Headless.Client;
using CloudNimble.Breakdance.Tests.Blazor.Headless.EhOff.Components;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless.EhOff
{

    /// <summary>
    /// Interactive WebAssembly with <c>WasmEnableExceptionHandling=false</c> boots in Starling.
    /// </summary>
    /// <remarks>
    /// Windows only until https://github.com/voltern-org/starling/issues/364 is fixed: on Linux, Starling runs a re-entrant
    /// WebAssembly export on a new thread, and Wasmtime traps with "call stack exhausted" because the store's stack limit
    /// came from the outer call's thread.
    /// </remarks>
    [TestClass]
    [DoNotParallelize]
    [OSCondition(OperatingSystems.Windows)]
    public class BlazorHeadlessWebAssemblyEhOffTests : BlazorHeadlessBreakdanceTestBase<WasmApp>
    {

        #region Constructors

        /// <summary>
        /// Arms WebAssembly against the EH-off Client assembly.
        /// </summary>
        public BlazorHeadlessWebAssemblyEhOffTests()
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
        /// A Client rebuilt without WASM exception handling becomes interactive and drives the typeahead.
        /// </summary>
        [TestMethod]
        public async Task WebAssembly_EhOff_TypeaheadSelectsApple()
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
