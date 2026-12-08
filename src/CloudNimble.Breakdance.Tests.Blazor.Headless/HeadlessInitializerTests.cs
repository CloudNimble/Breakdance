using CloudNimble.Breakdance.AspNetCore.Headless;
using CloudNimble.Breakdance.Blazor.Headless;
using CloudNimble.Breakdance.Tests.Blazor.Headless.Components;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// Verifies that <see cref="HeadlessInitializer"/> adds Breakdance's JS initializer to a hosted app that does nothing to
    /// ask for it, and that the states it writes can be read back.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class HeadlessInitializerTests : BlazorHeadlessBreakdanceTestBase<App>
    {

        #region Public Methods

        /// <summary>
        /// Stops the host and page session.
        /// </summary>
        [TestCleanup]
        public Task TearDownAsync() => TestTearDownAsync();

        /// <summary>
        /// Blazor's own list of initializers must come back with Breakdance's script added once.
        /// </summary>
        [TestMethod]
        public async Task InitializerList_IncludesTheBreakdanceScript_Once()
        {
            await TestSetupAsync();
            using var client = new HttpClient { BaseAddress = AppUrl };

            using var response = await client.GetAsync(HeadlessInitializer.ListRoute.TrimStart('/'));

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var modules = JsonSerializer.Deserialize<List<string>>(await response.Content.ReadAsStringAsync());
            modules.Should().ContainSingle(module => module == HeadlessInitializer.ScriptPath);
        }

        /// <summary>
        /// The script is served from the Breakdance assembly as a JavaScript module with Blazor's initializer callbacks.
        /// </summary>
        [TestMethod]
        public async Task Script_IsServedAsAJavaScriptModule()
        {
            await TestSetupAsync();
            using var client = new HttpClient { BaseAddress = AppUrl };

            using var response = await client.GetAsync(HeadlessInitializer.ScriptPath);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType!.MediaType.Should().Be("text/javascript");
            (await response.Content.ReadAsStringAsync()).Should()
                .Contain("export function afterWebStarted")
                .And.Contain("export function afterServerStarted")
                .And.Contain("export function afterWebAssemblyStarted");
        }

        /// <summary>
        /// Requests the middleware does not own must reach the app unchanged.
        /// </summary>
        [TestMethod]
        public async Task OtherRequests_ReachTheApp()
        {
            await TestSetupAsync();
            using var client = new HttpClient { BaseAddress = AppUrl };

            using var page = await client.GetAsync(string.Empty);
            using var missing = await client.GetAsync("_breakdance/not-a-file.js");

            page.StatusCode.Should().Be(HttpStatusCode.OK);
            missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        /// <summary>
        /// On an Interactive Server page, the script reports that Blazor and the Server runtime started, for one document.
        /// </summary>
        [TestMethod]
        public async Task ServerPage_ReportsWebStartedAndServerStarted_ForOneDocument()
        {
            await TestSetupAsync();

            var states = await ReadInitializerStatesAsync();

            states.Select(state => state.State).Should().Contain([HeadlessInitializer.WebStarted, HeadlessInitializer.ServerStarted])
                .And.NotContain(HeadlessInitializer.WebAssemblyStarted);
            states.Select(state => state.DocumentId).Distinct().Should().ContainSingle();
        }

        /// <summary>
        /// A reload is a new document, so its states carry a new id and the earlier document's are told apart from them.
        /// </summary>
        [TestMethod]
        public async Task Reload_ReportsItsStatesUnderANewDocumentId()
        {
            await TestSetupAsync();
            var first = (await ReadInitializerStatesAsync()).Select(state => state.DocumentId).Distinct().Single();

            await ReloadAsync();

            var ids = (await ReadInitializerStatesAsync()).Select(state => state.DocumentId).Distinct().ToList();
            ids.Should().HaveCount(2).And.Contain(first);
            (await DescribeInitializerStatesAsync()).Should().Contain(HeadlessInitializer.ServerStarted, "only the reloaded document's states are the current ones");
        }

        /// <summary>
        /// A Server-only app gets the script without the download watch, so the script starts no timer in its pages; an app
        /// that can run on WebAssembly gets the watch. The app's own initializers are kept, and the script is added once.
        /// </summary>
        [TestMethod]
        public void AddToManifest_AsksForTheDownloadWatch_OnlyWhenTheAppCanRunOnWebAssembly()
        {
            var own = JsonSerializer.SerializeToUtf8Bytes(new[] { "App.lib.module.js" });

            var server = JsonSerializer.Deserialize<List<string>>(HeadlessInitializer.AddToManifest(own, watchDownload: false));
            var webAssembly = JsonSerializer.Deserialize<List<string>>(HeadlessInitializer.AddToManifest(null, watchDownload: true));
            var twice = JsonSerializer.Deserialize<List<string>>(
                HeadlessInitializer.AddToManifest(HeadlessInitializer.AddToManifest(own, watchDownload: true), watchDownload: true));

            server.Should().Equal("App.lib.module.js", HeadlessInitializer.ScriptPath);
            webAssembly.Should().Equal(HeadlessInitializer.ScriptPath + HeadlessInitializer.WatchDownloadQuery);
            twice.Should().HaveCount(2);
        }

        /// <summary>
        /// A manifest that is not a list of module paths fails with a message that shows what it holds.
        /// </summary>
        [TestMethod]
        public void AddToManifest_WithAManifestThatIsNotAList_Throws()
        {
            var act = () => HeadlessInitializer.AddToManifest("{\"not\":\"a list\"}"u8.ToArray(), watchDownload: false);

            act.Should().Throw<InvalidOperationException>().WithMessage("*not a JSON array of strings*not*a list*");
        }

        /// <summary>
        /// Only lines the script wrote are states; each gives the state and the document that wrote it.
        /// </summary>
        [TestMethod]
        public void ReadStates_ReadsTheInitializersLines_AndSkipsTheRest()
        {
            BrowserConsoleEntry[] console =
            [
                new(DateTimeOffset.UtcNow, "Information", "[Info] [Breakdance.Headless] web-started document=abc-1"),
                new(DateTimeOffset.UtcNow, "Information", "[Info] The app logged this."),
                new(DateTimeOffset.UtcNow, "Error", "[Error] [Breakdance.Headless] has no document"),
                new(DateTimeOffset.UtcNow, "Information", "[Info] [Breakdance.Headless] webassembly-started document=abc-1\n"),
                new(DateTimeOffset.UtcNow, "Information", "[Breakdance.Headless] webassembly-resources-cached document=def-2"),
            ];

            HeadlessInitializer.ReadStates(console).Should().Equal(
                (HeadlessInitializer.WebStarted, "abc-1"),
                (HeadlessInitializer.WebAssemblyStarted, "abc-1"),
                (HeadlessInitializer.WebAssemblyResourcesCached, "def-2"));
        }

        #endregion

    }

}
