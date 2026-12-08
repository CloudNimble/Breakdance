using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Net;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Navigation APIs on the Interactive host.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class AspNetCoreHeadlessBreakdanceTestBaseNavigationTests : HeadlessHostTestBase
    {

        #region Public Methods

        /// <summary>
        /// Back at the first history entry must fail without leaving the page.
        /// </summary>
        [TestMethod]
        public async Task BackAsync_AtFirstEntry_Throws()
        {
            await FluentActions.Awaiting(() => BackAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*BackAsync*no history entry*");
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// Forward at the last history entry must fail without leaving the page.
        /// </summary>
        [TestMethod]
        public async Task ForwardAsync_AtLastEntry_Throws()
        {
            await FluentActions.Awaiting(() => ForwardAsync())
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*ForwardAsync*no history entry*");
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// Host navigation must reach another page and traverse history.
        /// </summary>
        [TestMethod]
        public async Task GoToAsync_OtherPage_ThenBack_ThenForward()
        {
            await GoToAsync("/other");
            await ShouldBeOnAsync("/other");
            await ShouldSeeAsync("[data-page='other']");
            await BackAsync();
            await ShouldBeOnAsync("/");
            await ShouldSeeAsync("h1", containing: "Home");
            await ForwardAsync();
            await ShouldBeOnAsync("/other");
            await ShouldSeeAsync("[data-page='other']");
        }

        /// <summary>
        /// A page the app answers normally reports status 200.
        /// </summary>
        [TestMethod]
        public async Task GetCurrentStateAsync_OnAMappedPage_ReportsHttpStatus200()
        {
            await GoToAsync("/other");

            (await GetCurrentStateAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        /// <summary>
        /// A route the app does not map still loads, as it does in a browser, and the state carries the 404.
        /// </summary>
        [TestMethod]
        public async Task GoToAsync_ToAnUnmappedRoute_LoadsThePage_AndReportsHttpStatus404()
        {
            await GoToAsync("/no-such-page");

            await ShouldBeOnAsync("/no-such-page");
            (await GetCurrentStateAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        /// <summary>
        /// Absolute URLs must navigate relative to the running host.
        /// </summary>
        [TestMethod]
        public async Task GoToAsync_AbsoluteUrl_Navigates()
        {
            var url = new Uri(AppUrl!, "other").ToString();
            await GoToAsync(url);
            await ShouldBeOnAsync("/other");
        }

        /// <summary>
        /// An unreachable URL must fail navigation.
        /// </summary>
        [TestMethod]
        public async Task GoToAsync_UnreachableUrl_Throws()
        {
            await FluentActions.Awaiting(() => GoToAsync("http://127.0.0.1:1/"))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*GoToAsync failed*");
        }

        /// <summary>
        /// Reload must keep the current URL.
        /// </summary>
        [TestMethod]
        public async Task ReloadAsync_KeepsCurrentPage()
        {
            await GoToAsync("/other");
            await ReloadAsync();
            await ShouldBeOnAsync("/other");
            await ShouldSeeAsync("[data-page='other']");
        }

        /// <summary>
        /// <see cref="CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase.ShouldBeOnAsync"/>
        /// times out when the path never matches.
        /// </summary>
        [TestMethod]
        public async Task ShouldBeOnAsync_UnknownPath_Throws()
        {
            await FluentActions.Awaiting(() => ShouldBeOnAsync("/not-a-page"))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*not-a-page*");
        }

        /// <summary>
        /// Clicking an in-app link must navigate.
        /// </summary>
        [TestMethod]
        public async Task ClickAsync_InAppLink_Navigates()
        {
            await ClickAsync("#other-page");
            await ShouldBeOnAsync("/other");
            await ShouldSeeAsync("[data-page='other']");
        }

        #endregion

    }

    /// <summary>
    /// Page-started navigations refused.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class AspNetCoreHeadlessRefuseNavigationTests : HeadlessHostTestBase
    {

        #region Constructors

        /// <summary>
        /// Refuses document navigations the page starts.
        /// </summary>
        public AspNetCoreHeadlessRefuseNavigationTests()
        {
            RefuseAppNavigations = true;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Clicking an external link must keep the current document.
        /// </summary>
        [TestMethod]
        public async Task ClickAsync_ExternalLink_KeepsTheDocument()
        {
            await ShouldBeOnAsync("/");
            await ClickAsync("#external-page");
            await ShouldBeOnAsync("/");
            await ShouldSeeAsync("h1", containing: "Home");
        }

        /// <summary>
        /// ClickAt on an external link must keep the current document when navigations are refused.
        /// </summary>
        [TestMethod]
        public async Task ClickAtAsync_ExternalLink_KeepsTheDocument()
        {
            var tree = await AccessibilityTreeAsync();
            var link = System.Linq.Enumerable.First(Flatten(tree), node => node.Role == "Link" && node.Name == "External");
            var state = await GetCurrentStateAsync();
            await ClickAtAsync(link.X + (link.Width / 2) - state.ScrollX, link.Y + (link.Height / 2) - state.ScrollY);
            await ShouldBeOnAsync("/");
            await ShouldSeeAsync("h1", containing: "Home");
        }

        /// <summary>
        /// Clicks that do not navigate still run when navigations are refused.
        /// </summary>
        [TestMethod]
        public async Task ClickAsync_Noop_SucceedsWhileRefusingNavigations()
        {
            await ClickAsync("#noop");
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// A coordinate click on an external link is swallowed when navigations are refused.
        /// </summary>
        [TestMethod]
        public async Task ClickAtAsync_RefusedNavigation_Completes()
        {
            var (x, y) = await HitPointAsync("#external-page", default);
            await ClickAtAsync(x, y);
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// An engine error result is swallowed when navigations are refused.
        /// </summary>
        [TestMethod]
        public async Task CompleteClickAsync_RefusedError_KeepsDocument()
        {
            var result = Starling.Common.Result<Starling.Engine.PageState, Starling.Engine.RenderError>.Err(new Starling.Engine.RenderError("refused"));
            await CompleteClickAsync(result, nameof(ClickAsync), default);
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// ClickAt on a checkbox still runs when navigations are refused.
        /// </summary>
        [TestMethod]
        public async Task ClickAtAsync_Checkbox_SucceedsWhileRefusingNavigations()
        {
            var tree = await AccessibilityTreeAsync();
            var box = System.Linq.Enumerable.Single(Flatten(tree), node => node.Role == "CheckBox");
            var state = await GetCurrentStateAsync();
            await ClickAtAsync(box.X + (box.Width / 2) - state.ScrollX, box.Y + (box.Height / 2) - state.ScrollY);
            await ShouldSeeAsync("[data-agreed]", containing: "yes");
        }

        #endregion

    }

}
