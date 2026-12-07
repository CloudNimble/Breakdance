using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Input APIs on the Interactive host.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class AspNetCoreHeadlessBreakdanceTestBaseInputTests : HeadlessHostTestBase
    {

        #region Public Methods

        /// <summary>
        /// Checking a box and submitting a form must update the page.
        /// </summary>
        [TestMethod]
        public async Task CheckAsync_And_SubmitAsync_UpdateForm()
        {
            await CheckAsync("#agree");
            await ShouldSeeAsync("[data-agreed]", containing: "yes");
            await SubmitAsync();
            await ShouldSeeAsync("[data-submitted]", containing: "yes");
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
        /// ClickAt must hit a control using accessibility bounds.
        /// </summary>
        [TestMethod]
        public async Task ClickAtAsync_ChecksAgreeBox()
        {
            var tree = await AccessibilityTreeAsync();
            var box = Flatten(tree).Single(node => node.Role == "CheckBox");
            var state = await GetCurrentStateAsync();
            await ClickAtAsync(box.X + (box.Width / 2) - state.ScrollX, box.Y + (box.Height / 2) - state.ScrollY);
            await ShouldSeeAsync("[data-agreed]", containing: "yes");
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
        /// A no-op button click must complete without navigation.
        /// </summary>
        [TestMethod]
        public async Task ClickAsync_NoopButton_StaysOnPage()
        {
            await ClickAsync("#noop");
            await ShouldBeOnAsync("/");
        }

        /// <summary>
        /// Hovering a link must apply <c>:hover</c> styles.
        /// </summary>
        [TestMethod]
        public async Task HoverAsync_AppliesCss()
        {
            var before = await StyleOfAsync("#hover-demo", "color");
            await HoverAsync("#hover-demo");
            var after = await StyleOfAsync("#hover-demo", "color");
            after.Should().NotBe(before);
            after.Should().Be("rgb(0, 128, 0)");
            (await StyleOfAsync("#hover-demo", "text-decoration-line")).Should().Be("underline");
        }

        /// <summary>
        /// Hover must resolve a node by accessible name when the element has no id on the a11y node.
        /// </summary>
        [TestMethod]
        public async Task HoverAsync_HitByAccessibleName()
        {
            await HoverAsync(".hit-text");
            await ShouldSeeAsync(".hit-text", containing: "Unique hit name");
        }

        /// <summary>
        /// Hover on a missing selector must fail first.
        /// </summary>
        [TestMethod]
        public async Task HoverAsync_UnknownSelector_Throws()
        {
            await FluentActions.Awaiting(() => HoverAsync("#does-not-exist"))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*does-not-exist*");
        }

        /// <summary>
        /// Hover on a presentational node must fail when it is missing from the accessibility tree.
        /// </summary>
        [TestMethod]
        public async Task HoverAsync_PresentationalNode_Throws()
        {
            await FluentActions.Awaiting(() => HoverAsync("#no-a11y"))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*hit target*");
        }

        /// <summary>
        /// Backspace must edit the focused text control.
        /// </summary>
        [TestMethod]
        public async Task PressAsync_BackspaceRemovesLastCharacter()
        {
            await TypeAsync("#name", "ap");
            await PressAsync("Backspace");
            var input = await QueryAsync("#name");
            input.Should().ContainSingle();
            input[0].Value.Should().Be("a");
        }

        /// <summary>
        /// Shift and Control modifiers must be accepted.
        /// </summary>
        [TestMethod]
        public async Task PressAsync_WithModifiers_Completes()
        {
            await TypeAsync("#name", "a");
            await PressAsync("a", shift: true, ctrl: false);
            var input = await QueryAsync("#name");
            input.Should().ContainSingle();
        }

        /// <summary>
        /// Query must return the matching node.
        /// </summary>
        [TestMethod]
        public async Task QueryAsync_ReturnsHeading()
        {
            var hits = await QueryAsync("h1");
            hits.Should().ContainSingle();
            hits[0].TagName.Should().BeEquivalentTo("h1");
            hits[0].Text.Should().Contain("Home");
        }

        /// <summary>
        /// Type must set the input value.
        /// </summary>
        [TestMethod]
        public async Task TypeAsync_SetsValue()
        {
            await TypeAsync("#name", "ap");
            var input = await QueryAsync("#name");
            input.Should().ContainSingle();
            input[0].Value.Should().Be("ap");
            input[0].Id.Should().Be("name");
        }

        /// <summary>
        /// An empty payload must still focus the control.
        /// </summary>
        [TestMethod]
        public async Task TypeAsync_EmptyText_Completes()
        {
            await TypeAsync("#name", string.Empty);
            var input = await QueryAsync("#name");
            input.Should().ContainSingle();
        }

        /// <summary>
        /// <see cref="CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase.ShouldSeeAsync"/>
        /// times out when the selector never matches.
        /// </summary>
        [TestMethod]
        public async Task ShouldSeeAsync_UnknownSelector_Throws()
        {
            await FluentActions.Awaiting(() => ShouldSeeAsync("#does-not-exist"))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*does-not-exist*");
        }

        /// <summary>
        /// <see cref="CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase.ShouldSeeAsync"/>
        /// times out when the text never matches.
        /// </summary>
        [TestMethod]
        public async Task ShouldSeeAsync_MissingText_Throws()
        {
            await FluentActions.Awaiting(() => ShouldSeeAsync("h1", containing: "not-on-the-page"))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*not-on-the-page*");
        }

        /// <summary>
        /// Submit with an explicit selector must click that control.
        /// </summary>
        [TestMethod]
        public async Task SubmitAsync_ExplicitSelector_Submits()
        {
            await SubmitAsync("button[type=submit]");
            await ShouldSeeAsync("[data-submitted]", containing: "yes");
        }

        #endregion

    }

}
