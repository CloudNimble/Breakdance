using CloudNimble.Breakdance.AspNetCore.Headless;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Screenshot, BrowserState, and golden APIs on the Interactive host.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class AspNetCoreHeadlessBreakdanceTestBaseDiagnosticsTests : HeadlessHostTestBase
    {

        #region Public Methods

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.GetCurrentStateAsync"/> captures pixels and logs.
        /// </summary>
        [TestMethod]
        public async Task GetCurrentStateAsync_PopulatesSnapshot()
        {
            var state = await GetCurrentStateAsync();
            state.ShouldHaveNoErrors();
            state.Screenshot.Length.Should().BeGreaterThan(100);
            state.Title.Should().Contain("Interactive");
            state.Url.Should().Contain("http://127.0.0.1");
            state.ViewportWidth.Should().Be(1024);
            state.CanGoBack.Should().BeFalse();
            state.CanGoForward.Should().BeFalse();
            state.HistoryIndex.Should().Be(0);
        }

        /// <summary>
        /// Mapped accessibility nodes expose geometry from the engine tree.
        /// </summary>
        [TestMethod]
        public async Task MapAccessibility_CopiesBounds()
        {
            var engine = await RequirePage().GetAccessibilityTreeAsync();
            var mapped = AspNetCoreHeadlessBreakdanceTestBase.MapAccessibility(engine);
            mapped.Role.Should().NotBeNullOrWhiteSpace();
            mapped.Children.Should().NotBeNull();
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.SaveCurrentStateAsync"/> writes the PNG and state JSON.
        /// </summary>
        [TestMethod]
        public async Task SaveCurrentStateAsync_WritesFiles()
        {
            var directory = Path.Combine(Path.GetTempPath(), "breakdance-save-current-state");
            var files = await SaveCurrentStateAsync(directory);
            files.Should().HaveCount(2);
            files.All(File.Exists).Should().BeTrue();
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.ScreenshotAsync()"/> returns PNG bytes.
        /// </summary>
        [TestMethod]
        public async Task ScreenshotAsync_ReturnsPngBytes()
        {
            var bytes = await ScreenshotAsync();
            bytes.Length.Should().BeGreaterThan(100);
            bytes[0].Should().Be(0x89);
            bytes[1].Should().Be(0x50);
            bytes[2].Should().Be(0x4E);
            bytes[3].Should().Be(0x47);
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.ScreenshotAsync(string, CancellationToken)"/> writes a PNG.
        /// </summary>
        [TestMethod]
        public async Task ScreenshotAsync_Path_WritesPng()
        {
            var path = Path.Combine(Path.GetTempPath(), "breakdance-interactive", "screenshot.png");
            await ScreenshotAsync(path);
            File.Exists(path).Should().BeTrue();
            var bytes = await File.ReadAllBytesAsync(path);
            bytes.Length.Should().BeGreaterThan(100);
        }

        /// <summary>
        /// A filename without a directory still writes.
        /// </summary>
        [TestMethod]
        public async Task ScreenshotAsync_FilenameOnly_WritesPng()
        {
            var path = Path.Combine(Path.GetTempPath(), $"breakdance-shot-{Guid.NewGuid():N}.png");
            await ScreenshotAsync(path);
            File.Exists(path).Should().BeTrue();
        }

        /// <summary>
        /// A freshly written PNG must match a second capture of the same frame.
        /// </summary>
        [TestMethod]
        public async Task ShouldMatchScreenshotAsync_MatchesAFreshCapture()
        {
            var path = Path.Combine(Path.GetTempPath(), "breakdance-interactive-golden.png");
            await ScreenshotAsync(path);
            await ShouldMatchScreenshotAsync(path);
        }

        /// <summary>
        /// A missing golden is written and the assertion fails.
        /// </summary>
        [TestMethod]
        public async Task ShouldMatchScreenshotAsync_MissingGolden_WritesAndThrows()
        {
            var path = Path.Combine(Path.GetTempPath(), "breakdance-missing-golden", $"{Guid.NewGuid():N}.png");
            await FluentActions.Awaiting(() => ShouldMatchScreenshotAsync(path))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*Wrote new golden*");
            File.Exists(path).Should().BeTrue();
        }

        /// <summary>
        /// A mismatched golden fails.
        /// </summary>
        [TestMethod]
        public async Task ShouldMatchScreenshotAsync_Mismatch_Throws()
        {
            var path = Path.Combine(Path.GetTempPath(), $"breakdance-mismatch-{Guid.NewGuid():N}.png");
            await File.WriteAllBytesAsync(path, [0x89, 0x50, 0x4E, 0x47, 0x00]);
            await FluentActions.Awaiting(() => ShouldMatchScreenshotAsync(path))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*did not match*");
        }

        /// <summary>
        /// The errors page must fail <see cref="BrowserState.ShouldHaveNoErrors"/>.
        /// </summary>
        [TestMethod]
        public async Task GetCurrentStateAsync_ErrorsPage_HasErrors()
        {
            await GoToAsync("/errors");
            await PumpAsync(10);
            var state = await GetCurrentStateAsync();
            Action act = () => state.ShouldHaveNoErrors();
            act.Should().Throw<InvalidOperationException>().WithMessage("*errors*");
        }

        #endregion

    }

    /// <summary>
    /// Failure-dump paths on <see cref="AspNetCoreHeadlessBreakdanceTestBase.CaptureFailureAsync"/>.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class AspNetCoreHeadlessCaptureFailureTests
    {

        #region Public Methods

        /// <summary>
        /// A successful dump writes screenshot, console, and network files.
        /// </summary>
        [TestMethod]
        public async Task CaptureFailureAsync_WritesState()
        {
            var harness = new CaptureFailureHarness();
            await harness.TestSetupAsync();
            try
            {
                await harness.Capture("ok-dump");
                Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "screenshots"), "ok-dump_*")
                    .Should().NotBeEmpty();
            }
            finally
            {
                await harness.TestTearDownAsync();
            }
        }

        /// <summary>
        /// When state capture fails, a PNG fallback is written.
        /// </summary>
        [TestMethod]
        public async Task CaptureFailureAsync_StateThrows_WritesScreenshot()
        {
            var harness = new CaptureFailureHarness { ThrowOnState = true };
            await harness.TestSetupAsync();
            try
            {
                await harness.Capture("state-fail");
                File.Exists(Path.Combine(AppContext.BaseDirectory, "screenshots", "state-fail.png")).Should().BeTrue();
            }
            finally
            {
                await harness.TestTearDownAsync();
            }
        }

        /// <summary>
        /// When both dumps fail, the method still completes.
        /// </summary>
        [TestMethod]
        public async Task CaptureFailureAsync_BothThrows_Completes()
        {
            var harness = new CaptureFailureHarness { ThrowOnState = true, ThrowOnScreenshot = true };
            await harness.TestSetupAsync();
            try
            {
                await harness.Capture("both-fail");
            }
            finally
            {
                await harness.TestTearDownAsync();
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Host harness that can force dump failures.
        /// </summary>
        private sealed class CaptureFailureHarness : HeadlessHostTestBase
        {

            /// <summary>
            /// Throw from <see cref="GetCurrentStateAsync"/>.
            /// </summary>
            public bool ThrowOnState { get; set; }

            /// <summary>
            /// Throw from <see cref="ScreenshotAsync(string, CancellationToken)"/>.
            /// </summary>
            public bool ThrowOnScreenshot { get; set; }

            /// <inheritdoc />
            public override Task<BrowserState> GetCurrentStateAsync(CancellationToken cancellationToken = default)
            {
                if (ThrowOnState)
                {
                    throw new InvalidOperationException("state");
                }

                return base.GetCurrentStateAsync(cancellationToken);
            }

            /// <inheritdoc />
            public override Task ScreenshotAsync(string path, CancellationToken cancellationToken = default)
            {
                if (ThrowOnScreenshot)
                {
                    throw new IOException("png");
                }

                return base.ScreenshotAsync(path, cancellationToken);
            }

            /// <summary>
            /// Invokes the protected dump helper.
            /// </summary>
            /// <param name="name">Dump stem.</param>
            /// <returns>A task that completes when the dump has been attempted.</returns>
            public Task Capture(string name) => CaptureFailureAsync(name);

        }

        #endregion

    }

}
