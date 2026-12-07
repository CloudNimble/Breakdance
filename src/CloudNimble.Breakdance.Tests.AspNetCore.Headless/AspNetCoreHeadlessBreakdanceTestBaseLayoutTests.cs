using CloudNimble.Breakdance.AspNetCore.Headless;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Layout, CSS, and accessibility APIs on the Interactive host.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class AspNetCoreHeadlessBreakdanceTestBaseLayoutTests : HeadlessHostTestBase
    {

        #region Public Methods

        /// <summary>
        /// The accessibility tree must include the page heading.
        /// </summary>
        [TestMethod]
        public async Task AccessibilityTreeAsync_IncludesHeading()
        {
            var tree = await AccessibilityTreeAsync();
            Flatten(tree).Should().Contain(node => node.Role == "Heading" && node.Name.Contains("Home"));
            var heading = Flatten(tree).Single(node => node.Role == "Heading");
            heading.HeadingLevel.Should().BeGreaterThan(0);
            heading.Width.Should().BeGreaterThan(0);
            heading.Height.Should().BeGreaterThan(0);
        }

        /// <summary>
        /// Engine accessibility flattening must include descendants.
        /// </summary>
        [TestMethod]
        public async Task FlattenEngineAccessibility_IncludesRoot()
        {
            var tree = await RequirePage().GetAccessibilityTreeAsync();
            var nodes = AspNetCoreHeadlessBreakdanceTestBase.FlattenEngineAccessibility(tree).ToList();
            nodes.Should().NotBeEmpty();
            nodes[0].Should().BeSameAs(tree);
        }

        /// <summary>
        /// Pumping zero times must complete.
        /// </summary>
        [TestMethod]
        public async Task PumpAsync_ZeroTimes_Completes()
        {
            await PumpAsync(0);
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// Resize must change the viewport and apply the narrow media query.
        /// </summary>
        [TestMethod]
        public async Task ResizeAsync_UpdatesViewport()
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
        /// ScrollTo must change the document offset.
        /// </summary>
        [TestMethod]
        public async Task ScrollToAsync_UpdatesOffset()
        {
            await ScrollToAsync(0, 400);
            var state = await GetCurrentStateAsync();
            state.ScrollY.Should().BeApproximately(400, 1);
        }

        /// <summary>
        /// Device scale must change the frame size relative to the CSS viewport.
        /// </summary>
        [TestMethod]
        public async Task SetScaleAsync_UpdatesFrameSize()
        {
            await SetScaleAsync(2);
            var state = await GetCurrentStateAsync();
            state.FrameWidth.Should().Be(state.ViewportWidth * 2);
            state.FrameHeight.Should().Be(state.ViewportHeight * 2);
        }

        /// <summary>
        /// StyleOf must return a computed CSS value.
        /// </summary>
        [TestMethod]
        public async Task StyleOfAsync_ReturnsColor()
        {
            var color = await StyleOfAsync("#hover-demo", "color");
            color.Should().NotBeNullOrWhiteSpace();
        }

        #endregion

    }

}
