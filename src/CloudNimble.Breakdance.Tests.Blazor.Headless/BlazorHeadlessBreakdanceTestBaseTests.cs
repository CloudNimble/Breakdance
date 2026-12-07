using CloudNimble.Breakdance.AspNetCore.Headless;
using CloudNimble.Breakdance.Blazor.Headless;
using CloudNimble.Breakdance.Tests.Blazor.Headless.Components;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// End-to-end Interactive Server tests driven by Starling through
    /// <see cref="BlazorHeadlessBreakdanceTestBase{TRoot}"/>.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BlazorHeadlessBreakdanceTestBaseTests : BlazorHeadlessBreakdanceTestBase<App>
    {

        #region Public Methods

        /// <summary>
        /// Starts Kestrel and waits until the circuit is interactive.
        /// </summary>
        [TestInitialize]
        public Task SetupAsync() => TestSetupAsync();

        /// <summary>
        /// Stops the host and page session.
        /// </summary>
        [TestCleanup]
        public Task TearDownAsync() => TestTearDownAsync();

        /// <summary>
        /// Setup must open a circuit and apply the first render batches.
        /// </summary>
        [TestMethod]
        public void Circuit_ShouldHaveOpened_AfterSetup()
        {
            Circuit.ShouldHaveOpened().ShouldHaveHandledEvents();
        }

        /// <summary>
        /// <see cref="BlazorHeadlessBreakdanceTestBase.ScreenshotAsync(string, System.Threading.CancellationToken)"/>
        /// must write a PNG of the current viewport.
        /// </summary>
        [TestMethod]
        public async Task Screenshot_WritesPng()
        {
            var path = Path.Combine(Path.GetTempPath(), "breakdance-interactive-screenshot.png");
            await ScreenshotAsync(path);

            File.Exists(path).Should().BeTrue();
            var bytes = await File.ReadAllBytesAsync(path);
            bytes.Length.Should().BeGreaterThan(100);
            bytes[0].Should().Be(0x89);
            bytes[1].Should().Be(0x50);
            bytes[2].Should().Be(0x4E);
            bytes[3].Should().Be(0x47);
        }

        /// <summary>
        /// Typing into the typeahead and clicking a match must go through the live circuit.
        /// </summary>
        [TestMethod]
        public async Task Typeahead_TypesAndSelectsApple()
        {
            Circuit.ShouldHaveOpened();
            await TypeAsync("input[role='combobox']", "ap");
            await ShouldSeeAsync("[data-option='Apple']");
            await ShouldSeeAsync("[data-option='Apricot']");
            var input = await QueryAsync("input[role='combobox']");
            input.Should().ContainSingle();
            input[0].Value.Should().Be("ap");
            await ClickAsync("[data-option='Apple']");
            await ShouldSeeAsync("[data-selected]", containing: "Apple");
            Circuit.ShouldHaveHandledEvents();
        }

        /// <summary>
        /// <see cref="BlazorHeadlessBreakdanceTestBase.GetCurrentStateAsync"/> captures pixels and logs and saves the PNG plus state JSON.
        /// </summary>
        [TestMethod]
        public async Task GetCurrentState_SavesScreenshotAndState()
        {
            var state = await GetCurrentStateAsync();
            state.ShouldHaveNoErrors();
            state.Screenshot.Length.Should().BeGreaterThan(100);
            state.Title.Should().Contain("Headless");
            state.Url.Should().Contain("http://127.0.0.1");
            state.ViewportWidth.Should().Be(1024);
            state.CanGoBack.Should().BeFalse();
            state.CanGoForward.Should().BeFalse();
            state.HistoryIndex.Should().Be(0);
            var directory = Path.Combine(Path.GetTempPath(), "breakdance-browser-state");
            var files = await state.SaveAsync(directory);
            files.Should().HaveCount(2);
            files.All(File.Exists).Should().BeTrue();
            Path.GetFileName(files[0]).Should().StartWith("Screenshot_");
            Path.GetFileName(files[1]).Should().StartWith("BrowserState_");
            var screenshot = await state.SaveScreenshotAsync(directory, "dump_{object}");
            Path.GetFileName(screenshot).Should().Be("dump_Screenshot.png");
        }

        /// <summary>
        /// Hovering a link must apply <c>:hover</c> styles.
        /// </summary>
        [TestMethod]
        public async Task Hover_AppliesCss()
        {
            var before = await StyleOfAsync("#hover-demo", "color");
            await HoverAsync("#hover-demo");
            var after = await StyleOfAsync("#hover-demo", "color");
            after.Should().NotBe(before);
            after.Should().Be("rgb(0, 128, 0)");
            (await StyleOfAsync("#hover-demo", "text-decoration-line")).Should().Be("underline");
        }

        /// <summary>
        /// Checking a box and submitting a form must update bound Blazor state.
        /// </summary>
        [TestMethod]
        public async Task Form_CheckAndSubmit()
        {
            await CheckAsync("#agree");
            await ShouldSeeAsync("[data-agreed]", containing: "yes");
            await SubmitAsync();
            await ShouldSeeAsync("[data-submitted]", containing: "yes");
        }

        /// <summary>
        /// Host navigation must reach another Interactive Server page and traverse history.
        /// </summary>
        [TestMethod]
        public async Task GoTo_OtherPage_ThenBack_ThenForward()
        {
            await GoToAsync("/other");
            await ShouldBeOnAsync("/other");
            await ShouldSeeAsync("[data-page='other']");
            await FluentActions.Awaiting(() => ForwardAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*ForwardAsync*no history entry*");
            await BackAsync();
            await ShouldBeOnAsync("/");
            await ShouldSeeAsync("h1", containing: "Typeahead");
            await ForwardAsync();
            await ShouldBeOnAsync("/other");
            await ShouldSeeAsync("[data-page='other']");
        }

        /// <summary>
        /// Reload must keep the current URL and open a new circuit.
        /// </summary>
        [TestMethod]
        public async Task Reload_ReopensCircuitOnSamePage()
        {
            await GoToAsync("/other");
            var opened = CircuitProbe.OpenedIds.Count;
            await ReloadAsync();
            await ShouldBeOnAsync("/other");
            await ShouldSeeAsync("[data-page='other']");
            CircuitProbe.OpenedIds.Count.Should().BeGreaterThan(opened);
        }

        /// <summary>
        /// Backspace must edit the focused text control through the circuit.
        /// </summary>
        [TestMethod]
        public async Task Press_BackspaceRemovesLastCharacter()
        {
            await TypeAsync("input[role='combobox']", "ap");
            await PressAsync("Backspace");
            var input = await QueryAsync("input[role='combobox']");
            input.Should().ContainSingle();
            input[0].Value.Should().Be("a");
        }

        /// <summary>
        /// ScrollTo must change the document offset reported by <see cref="BlazorHeadlessBreakdanceTestBase.GetCurrentStateAsync"/>.
        /// </summary>
        [TestMethod]
        public async Task ScrollTo_UpdatesOffset()
        {
            await ScrollToAsync(0, 400);
            var state = await GetCurrentStateAsync();
            state.ScrollY.Should().BeApproximately(400, 1);
        }

        /// <summary>
        /// Back and forward at the first history entry must fail without leaving the page.
        /// </summary>
        [TestMethod]
        public async Task History_AtFirstEntry_BackAndForwardThrow()
        {
            await FluentActions.Awaiting(() => BackAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*BackAsync*no history entry*");
            await FluentActions.Awaiting(() => ForwardAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*ForwardAsync*no history entry*");
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// Clicks outside the viewport must be rejected.
        /// </summary>
        [TestMethod]
        public async Task ClickAtAsync_OutsideViewport_Throws()
        {
            await FluentActions.Awaiting(() => ClickAtAsync(1024, 0))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("x");
            await FluentActions.Awaiting(() => ClickAtAsync(0, 768))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("y");
        }

        /// <summary>
        /// A selector that matches nothing must fail before a click is dispatched.
        /// </summary>
        [TestMethod]
        public async Task ClickAsync_UnknownSelector_Throws()
        {
            await FluentActions.Awaiting(() => ClickAsync("#does-not-exist"))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*does-not-exist*");
        }

        /// <summary>
        /// ClickAt must hit a control using accessibility bounds.
        /// </summary>
        [TestMethod]
        public async Task ClickAt_ChecksAgreeBox()
        {
            var tree = await AccessibilityTreeAsync();
            var box = Flatten(tree).Single(node => node.Role == "CheckBox");
            var state = await GetCurrentStateAsync();
            await ClickAtAsync(box.X + (box.Width / 2) - state.ScrollX, box.Y + (box.Height / 2) - state.ScrollY);
            await ShouldSeeAsync("[data-agreed]", containing: "yes");
        }

        /// <summary>
        /// A freshly written PNG must match a second capture of the same frame.
        /// </summary>
        [TestMethod]
        public async Task ShouldMatchScreenshot_MatchesAFreshCapture()
        {
            var path = Path.Combine(Path.GetTempPath(), "breakdance-interactive-golden.png");
            await ScreenshotAsync(path);
            await ShouldMatchScreenshotAsync(path);
        }

        /// <summary>
        /// Resize must change the viewport reported by <see cref="BlazorHeadlessBreakdanceTestBase.GetCurrentStateAsync"/>.
        /// </summary>
        [TestMethod]
        public async Task Resize_UpdatesViewport()
        {
            var before = await StyleOfAsync("h1", "color");
            await ResizeAsync(400, 300);
            var state = await GetCurrentStateAsync();
            state.ViewportWidth.Should().Be(400);
            state.ViewportHeight.Should().Be(300);
            var after = await StyleOfAsync("h1", "color");
            after.Should().NotBe(before);
            after.Should().Be("rgb(255, 0, 0)");
        }

        /// <summary>
        /// Device scale must change the frame size relative to the CSS viewport.
        /// </summary>
        [TestMethod]
        public async Task SetScale_UpdatesFrameSize()
        {
            await SetScaleAsync(2);
            var state = await GetCurrentStateAsync();
            state.FrameWidth.Should().Be(state.ViewportWidth * 2);
            state.FrameHeight.Should().Be(state.ViewportHeight * 2);
        }

        /// <summary>
        /// The accessibility tree must include the page heading.
        /// </summary>
        [TestMethod]
        public async Task AccessibilityTree_IncludesHeading()
        {
            var tree = await AccessibilityTreeAsync();
            Flatten(tree).Should().Contain(node => node.Role == "Heading" && node.Name.Contains("Typeahead"));
        }

        #endregion

        #region Private Methods

        private static IEnumerable<HeadlessAccessibilityNode> Flatten(HeadlessAccessibilityNode node)
        {
            yield return node;
            foreach (var child in node.Children)
            {
                foreach (var descendant in Flatten(child))
                {
                    yield return descendant;
                }
            }
        }

        #endregion

    }

    /// <summary>
    /// Interactive tests with page-started navigations refused.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BlazorHeadlessRefuseNavigationTests : BlazorHeadlessBreakdanceTestBase<App>
    {

        #region Constructors

        /// <summary>
        /// Refuses document navigations the page starts.
        /// </summary>
        public BlazorHeadlessRefuseNavigationTests()
        {
            RefuseAppNavigations = true;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Starts Kestrel and waits until the circuit is interactive.
        /// </summary>
        [TestInitialize]
        public Task SetupAsync() => TestSetupAsync();

        /// <summary>
        /// Stops the host and page session.
        /// </summary>
        [TestCleanup]
        public Task TearDownAsync() => TestTearDownAsync();

        /// <summary>
        /// Clicking an in-app link must not leave the current document.
        /// </summary>
        [TestMethod]
        public async Task ClickingLink_DoesNotLeaveThePage()
        {
            await ShouldBeOnAsync("/");
            await ClickAsync("#external-page");
            await ShouldBeOnAsync("/");
            await ShouldSeeAsync("h1", containing: "Typeahead");
        }

        #endregion

    }

}
