using CloudNimble.Breakdance.AspNetCore.Headless;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Host-free tests for <see cref="BrowserState"/> save helpers and error checks.
    /// </summary>
    [TestClass]
    public class BrowserStateTests
    {

        #region Public Methods

        /// <summary>
        /// Default directory is <c>browser-state</c> under the test host.
        /// </summary>
        [TestMethod]
        public void EnsureDirectory_Null_UsesBaseDirectory()
        {
            var path = BrowserState.EnsureDirectory(null);
            path.Should().Be(Path.Combine(AppContext.BaseDirectory, "browser-state"));
            Directory.Exists(path).Should().BeTrue();
        }

        /// <summary>
        /// Screenshot artifacts always use <c>.png</c>.
        /// </summary>
        [TestMethod]
        public void ExtensionFor_Screenshot_IsPng()
        {
            BrowserState.ExtensionFor(null, nameof(BrowserState.Screenshot)).Should().Be(".png");
            BrowserState.ExtensionFor("dump", nameof(BrowserState.Screenshot)).Should().Be(".png");
        }

        /// <summary>
        /// BrowserState artifacts always use <c>.json</c>.
        /// </summary>
        [TestMethod]
        public void ExtensionFor_BrowserState_IsJson()
        {
            BrowserState.ExtensionFor(null, nameof(BrowserState)).Should().Be(".json");
            BrowserState.ExtensionFor("dump", nameof(BrowserState)).Should().Be(".json");
        }

        /// <summary>
        /// Console and network share <c>.json</c> when <c>{object}</c> is in the stem.
        /// </summary>
        [TestMethod]
        public void ExtensionFor_ObjectToken_IsJson()
        {
            BrowserState.ExtensionFor("{object}_{timestamp}", nameof(BrowserState.ConsoleLog)).Should().Be(".json");
            BrowserState.ExtensionFor("{OBJECT}", nameof(BrowserState.NetworkLog)).Should().Be(".json");
        }

        /// <summary>
        /// Console and network use distinct suffixes when the stem has no <c>{object}</c> token.
        /// </summary>
        [TestMethod]
        public void ExtensionFor_WithoutObjectToken_UsesDistinctSuffixes()
        {
            BrowserState.ExtensionFor("dump", nameof(BrowserState.ConsoleLog)).Should().Be(".console.json");
            BrowserState.ExtensionFor("dump", nameof(BrowserState.NetworkLog)).Should().Be(".network.json");
        }

        /// <summary>
        /// Stem tokens are replaced case-insensitively.
        /// </summary>
        [TestMethod]
        public void ResolveStem_ReplacesTokens()
        {
            BrowserState.ResolveStem(null, "Screenshot", "TS").Should().Be("Screenshot_TS");
            BrowserState.ResolveStem("dump_{OBJECT}", "ConsoleLog", "TS").Should().Be("dump_ConsoleLog");
            BrowserState.ResolveStem("fixed", "NetworkLog", "TS").Should().Be("fixed");
        }

        /// <summary>
        /// <see cref="BrowserState.SaveAsync"/> writes the PNG and a JSON of this instance without the screenshot.
        /// </summary>
        [TestMethod]
        public async Task SaveAsync_WritesScreenshotAndState()
        {
            var state = CreateState();
            var directory = Path.Combine(Path.GetTempPath(), "breakdance-browser-state-save");
            var files = await state.SaveAsync(directory);
            files.Should().HaveCount(2);
            files.All(File.Exists).Should().BeTrue();
            Path.GetFileName(files[0]).Should().StartWith("Screenshot_");
            Path.GetFileName(files[1]).Should().StartWith("BrowserState_");
            Path.GetExtension(files[1]).Should().Be(".json");

            var json = await File.ReadAllTextAsync(files[1]);
            json.Should().Contain("\"Url\":");
            json.Should().Contain("\"ConsoleLog\":");
            json.Should().Contain("\"NetworkLog\":");
            json.Should().NotContain("\"Screenshot\":");
            json.Should().Contain("\"StatusCode\": 200", "a status is written as its number");
            json.Should().NotContain("\"OK\"", "a status is not written as its name");

            var restored = JsonSerializer.Deserialize<BrowserState>(json, BrowserState.JsonOptions);
            restored.Should().NotBeNull();
            restored!.Url.Should().Be(state.Url);
            restored.Title.Should().Be(state.Title);
            restored.ConsoleLog.Should().HaveCount(state.ConsoleLog.Count);
            restored.NetworkLog.Should().HaveCount(state.NetworkLog.Count);
            restored.Screenshot.Should().BeEmpty();
            restored.StatusCode.Should().Be(HttpStatusCode.OK);
            restored.NetworkLog[0].StatusCode.Should().Be(HttpStatusCode.OK);
        }

        /// <summary>
        /// Public save helpers without a shared timestamp still write files.
        /// </summary>
        [TestMethod]
        public async Task SaveHelpers_WithoutSharedTimestamp_WriteFiles()
        {
            var state = CreateState();
            var directory = Path.Combine(Path.GetTempPath(), "breakdance-browser-state-helpers");
            var screenshot = await state.SaveScreenshotAsync(directory, "dump_{object}");
            var console = await state.SaveConsoleLogAsync(directory, "dump_{object}");
            var network = await state.SaveNetworkLogAsync(directory, "dump_{object}");
            Path.GetFileName(screenshot).Should().Be("dump_Screenshot.png");
            Path.GetFileName(console).Should().Be("dump_ConsoleLog.json");
            Path.GetFileName(network).Should().Be("dump_NetworkLog.json");
        }

        /// <summary>
        /// A stem without <c>{object}</c> uses distinct console and network extensions.
        /// </summary>
        [TestMethod]
        public async Task SaveHelpers_WithoutObjectToken_UseDistinctExtensions()
        {
            var state = CreateState();
            var directory = Path.Combine(Path.GetTempPath(), "breakdance-browser-state-distinct");
            var console = await state.SaveConsoleLogAsync(directory, "dump", default);
            var network = await state.SaveNetworkLogAsync(directory, "dump", default);
            Path.GetFileName(console).Should().Be("dump.console.json");
            Path.GetFileName(network).Should().Be("dump.network.json");
        }

        /// <summary>
        /// A clean log must return this instance.
        /// </summary>
        [TestMethod]
        public void ShouldHaveNoErrors_WhenClean_ReturnsThis()
        {
            var state = CreateState();
            state.ShouldHaveNoErrors().Should().BeSameAs(state);
        }

        /// <summary>
        /// A completed request with no status code is not a failure.
        /// </summary>
        [TestMethod]
        public void ShouldHaveNoErrors_NullStatusWithoutError_Succeeds()
        {
            var state = new BrowserState
            {
                NetworkLog = [new BrowserNetworkEntry("http://x", "GET", null, TimeSpan.Zero, null)]
            };
            state.ShouldHaveNoErrors().Should().BeSameAs(state);
        }

        /// <summary>
        /// Console Error lines fail the check.
        /// </summary>
        [TestMethod]
        public void ShouldHaveNoErrors_ConsoleError_Throws()
        {
            var state = new BrowserState
            {
                ConsoleLog = [new BrowserConsoleEntry(DateTimeOffset.UtcNow, "Error", "boom")]
            };
            Action act = () => state.ShouldHaveNoErrors();
            act.Should().Throw<InvalidOperationException>().WithMessage("*boom*");
        }

        /// <summary>
        /// Console Critical lines fail the check.
        /// </summary>
        [TestMethod]
        public void ShouldHaveNoErrors_ConsoleCritical_Throws()
        {
            var state = new BrowserState
            {
                ConsoleLog = [new BrowserConsoleEntry(DateTimeOffset.UtcNow, "Critical", "fatal")]
            };
            Action act = () => state.ShouldHaveNoErrors();
            act.Should().Throw<InvalidOperationException>().WithMessage("*fatal*");
        }

        /// <summary>
        /// Network status codes of 400 and above fail the check.
        /// </summary>
        [TestMethod]
        public void ShouldHaveNoErrors_NetworkStatus_Throws()
        {
            var state = new BrowserState
            {
                NetworkLog = [new BrowserNetworkEntry("http://x", "GET", HttpStatusCode.NotFound, TimeSpan.Zero, null)]
            };
            Action act = () => state.ShouldHaveNoErrors();
            act.Should().Throw<InvalidOperationException>().WithMessage("*404*");
        }

        /// <summary>
        /// Network transport errors fail the check.
        /// </summary>
        [TestMethod]
        public void ShouldHaveNoErrors_NetworkError_Throws()
        {
            var state = new BrowserState
            {
                NetworkLog = [new BrowserNetworkEntry("http://x", "GET", null, TimeSpan.Zero, "cors")]
            };
            Action act = () => state.ShouldHaveNoErrors();
            act.Should().Throw<InvalidOperationException>().WithMessage("*cors*");
        }

        /// <summary>
        /// <see cref="BrowserState.UtcTimestamp"/> is a UTC stamp with a Z suffix.
        /// </summary>
        [TestMethod]
        public void UtcTimestamp_IsUtc()
        {
            var stamp = BrowserState.UtcTimestamp();
            stamp.Should().MatchRegex(@"^\d{8}T\d{9}Z$");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// A state with a tiny PNG payload and empty logs.
        /// </summary>
        /// <returns>The state.</returns>
        private static BrowserState CreateState() =>
            new()
            {
                Screenshot = [0x89, 0x50, 0x4E, 0x47],
                ConsoleLog = [new BrowserConsoleEntry(DateTimeOffset.UtcNow, "Information", "ok")],
                NetworkLog = [new BrowserNetworkEntry("http://x", "GET", HttpStatusCode.OK, TimeSpan.FromMilliseconds(1), null)],
                StatusCode = HttpStatusCode.OK,
                Url = "http://127.0.0.1:5000/",
                Title = "Interactive tests",
                ViewportWidth = 1024,
                ViewportHeight = 768
            };

        #endregion

    }

}
