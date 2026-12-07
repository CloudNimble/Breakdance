using CloudNimble.Breakdance.Blazor.Headless;
using CloudNimble.Breakdance.Tests.Blazor.Headless.Components;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Blazor.Headless
{

    /// <summary>
    /// Argument and history guards on <see cref="BlazorHeadlessBreakdanceTestBase"/> that do not need a live host.
    /// </summary>
    [TestClass]
#pragma warning disable BREAK5102 // This class must not start Kestrel; it asserts pre-setup argument guards.
    public class BlazorHeadlessBreakdanceTestBaseGuardTests : BlazorHeadlessBreakdanceTestBase<App>
    {

        #region Public Methods

        /// <summary>
        /// Driving the page before <see cref="BlazorHeadlessBreakdanceTestBase.TestSetupAsync"/> must fail first.
        /// </summary>
        [TestMethod]
        public async Task Actions_BeforeSetup_Throw()
        {
            await FluentActions.Awaiting(() => GetCurrentStateAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            await FluentActions.Awaiting(() => ClickAtAsync(0, 0)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            await FluentActions.Awaiting(() => BackAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            await FluentActions.Awaiting(() => ForwardAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
        }

        /// <summary>
        /// Blank selectors and keys must be rejected before they reach the engine.
        /// </summary>
        [TestMethod]
        public async Task BlankArguments_ThrowArgumentException()
        {
            await FluentActions.Awaiting(() => ClickAsync(" ")).Should().ThrowAsync<ArgumentException>().WithParameterName("selector");
            await FluentActions.Awaiting(() => CheckAsync("")).Should().ThrowAsync<ArgumentException>().WithParameterName("selector");
            await FluentActions.Awaiting(() => HoverAsync("\t")).Should().ThrowAsync<ArgumentException>().WithParameterName("selector");
            await FluentActions.Awaiting(() => QueryAsync(" ")).Should().ThrowAsync<ArgumentException>().WithParameterName("selector");
            await FluentActions.Awaiting(() => ShouldSeeAsync("")).Should().ThrowAsync<ArgumentException>().WithParameterName("selector");
            await FluentActions.Awaiting(() => TypeAsync(" ", "ap")).Should().ThrowAsync<ArgumentException>().WithParameterName("selector");
            await FluentActions.Awaiting(() => StyleOfAsync(" ", "color")).Should().ThrowAsync<ArgumentException>().WithParameterName("selector");
            await FluentActions.Awaiting(() => StyleOfAsync("h1", " ")).Should().ThrowAsync<ArgumentException>().WithParameterName("property");
            await FluentActions.Awaiting(() => GoToAsync(" ")).Should().ThrowAsync<ArgumentException>().WithParameterName("path");
            await FluentActions.Awaiting(() => ShouldBeOnAsync("")).Should().ThrowAsync<ArgumentException>().WithParameterName("pathFragment");
            await FluentActions.Awaiting(() => PressAsync(" ")).Should().ThrowAsync<ArgumentException>().WithParameterName("key");
            await FluentActions.Awaiting(() => ScreenshotAsync(" ")).Should().ThrowAsync<ArgumentException>().WithParameterName("path");
            await FluentActions.Awaiting(() => ShouldMatchScreenshotAsync("")).Should().ThrowAsync<ArgumentException>().WithParameterName("expectedPath");
            await FluentActions.Awaiting(() => SubmitAsync(" ")).Should().ThrowAsync<ArgumentException>().WithParameterName("selector");
        }

        /// <summary>
        /// Negative click coordinates must be rejected before they reach the engine.
        /// </summary>
        [TestMethod]
        public async Task ClickAtAsync_NegativeX_Throws()
        {
            await FluentActions.Awaiting(() => ClickAtAsync(-1, 10))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("x");
        }

        /// <summary>
        /// Negative click coordinates must be rejected before they reach the engine.
        /// </summary>
        [TestMethod]
        public async Task ClickAtAsync_NegativeY_Throws()
        {
            await FluentActions.Awaiting(() => ClickAtAsync(10, -0.5))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("y");
        }

        /// <summary>
        /// Non-finite click coordinates must be rejected.
        /// </summary>
        [TestMethod]
        public async Task ClickAtAsync_NaN_Throws()
        {
            await FluentActions.Awaiting(() => ClickAtAsync(double.NaN, 0))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("x");
            await FluentActions.Awaiting(() => ClickAtAsync(0, double.PositiveInfinity))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("y");
        }

        /// <summary>
        /// Non-positive viewports must be rejected before they reach the engine.
        /// </summary>
        [TestMethod]
        public async Task ResizeAsync_NonPositive_Throws()
        {
            await FluentActions.Awaiting(() => ResizeAsync(0, 300))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("width");
            await FluentActions.Awaiting(() => ResizeAsync(-1, 300))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("width");
            await FluentActions.Awaiting(() => ResizeAsync(400, 0))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("height");
            await FluentActions.Awaiting(() => ResizeAsync(400, -8))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("height");
        }

        /// <summary>
        /// Non-finite scroll offsets must be rejected.
        /// </summary>
        [TestMethod]
        public async Task ScrollToAsync_NonFinite_Throws()
        {
            await FluentActions.Awaiting(() => ScrollToAsync(double.NaN, 0))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("x");
            await FluentActions.Awaiting(() => ScrollToAsync(0, double.NegativeInfinity))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("y");
        }

        /// <summary>
        /// Scale must be finite and positive.
        /// </summary>
        [TestMethod]
        public async Task SetScaleAsync_NonPositiveOrNonFinite_Throws()
        {
            await FluentActions.Awaiting(() => SetScaleAsync(0))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("scale");
            await FluentActions.Awaiting(() => SetScaleAsync(-1))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("scale");
            await FluentActions.Awaiting(() => SetScaleAsync(double.NaN))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("scale");
        }

        /// <summary>
        /// Unknown CSS property names must be rejected without talking to the page.
        /// </summary>
        [TestMethod]
        public async Task StyleOfAsync_UnknownProperty_Throws()
        {
            await FluentActions.Awaiting(() => StyleOfAsync("h1", "not-a-css-property"))
                .Should().ThrowAsync<ArgumentException>()
                .WithParameterName("property");
        }

        /// <summary>
        /// <see cref="BlazorHeadlessBreakdanceTestBase.TypeAsync"/> must reject a null payload.
        /// </summary>
        [TestMethod]
        public async Task TypeAsync_NullText_Throws()
        {
            await FluentActions.Awaiting(() => TypeAsync("input", null!))
                .Should().ThrowAsync<ArgumentNullException>()
                .WithParameterName("text");
        }

        #endregion

    }

#pragma warning restore BREAK5102

    /// <summary>
    /// Argument guards on <see cref="CircuitAssertions"/>.
    /// </summary>
    [TestClass]
    public class CircuitAssertionsGuardTests
    {

        #region Public Methods

        /// <summary>
        /// A null probe must be rejected.
        /// </summary>
        [TestMethod]
        public void Constructor_NullProbe_Throws()
        {
            Action act = () => _ = new CircuitAssertions(null!);
            act.Should().Throw<ArgumentNullException>().WithParameterName("probe");
        }

        /// <summary>
        /// Negative inbound floors must be rejected.
        /// </summary>
        [TestMethod]
        public void ShouldHaveHandledEvents_NegativeAtLeast_Throws()
        {
            var assertions = new CircuitAssertions(new CircuitProbe());
            Action act = () => assertions.ShouldHaveHandledEvents(-1);
            act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("atLeast");
        }

        /// <summary>
        /// Negative previous inbound counts must be rejected.
        /// </summary>
        [TestMethod]
        public void ShouldHaveHandledEvents_NegativePreviousInbound_Throws()
        {
            var assertions = new CircuitAssertions(new CircuitProbe());
            Action act = () => assertions.ShouldHaveHandledEvents(-1, 1);
            act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("previousInbound");
        }

        #endregion

    }

}
