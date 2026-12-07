using CloudNimble.Breakdance.AspNetCore.Headless;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Starling.Css.Properties;
using System;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.AspNetCore.Headless
{

    /// <summary>
    /// Argument guards on <see cref="AspNetCoreHeadlessBreakdanceTestBase"/> that do not need a live host.
    /// </summary>
    [TestClass]
#pragma warning disable BREAK5102 // This class must not start Kestrel; it asserts pre-setup argument guards.
    public class AspNetCoreHeadlessBreakdanceTestBaseGuardTests : AspNetCoreHeadlessBreakdanceTestBase
    {

        #region Public Methods

        /// <summary>
        /// Driving the page before <see cref="AspNetCoreHeadlessBreakdanceTestBase.TestSetupAsync"/> must fail first.
        /// </summary>
        [TestMethod]
        public async Task Actions_BeforeSetup_Throw()
        {
            await FluentActions.Awaiting(() => GetCurrentStateAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            await FluentActions.Awaiting(() => ClickAtAsync(0, 0)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            await FluentActions.Awaiting(() => BackAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            await FluentActions.Awaiting(() => ForwardAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            await FluentActions.Awaiting(() => GoToAsync("/other")).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            await FluentActions.Awaiting(() => ReloadAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage("*TestSetupAsync*");
            Action ensure = EnsurePage;
            ensure.Should().Throw<InvalidOperationException>().WithMessage("*TestSetupAsync*");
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
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.CaptureFailureAsync"/> is a no-op when no page is open.
        /// </summary>
        [TestMethod]
        public async Task CaptureFailureAsync_WithoutPage_Completes()
        {
            await CaptureFailureAsync("unused");
            HasPage.Should().BeFalse();
        }

        /// <summary>
        /// Known CSS names must parse to Starling property ids.
        /// </summary>
        [TestMethod]
        public void ParseProperty_KnownName_ReturnsPropertyId()
        {
            AspNetCoreHeadlessBreakdanceTestBase.ParseProperty("color", "property").Should().Be(PropertyId.Color);
            AspNetCoreHeadlessBreakdanceTestBase.ParseProperty("text-decoration-line", "property").Should().Be(PropertyId.TextDecorationLine);
            AspNetCoreHeadlessBreakdanceTestBase.ParseProperty("BackgroundColor", "property").Should().Be(PropertyId.BackgroundColor);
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
            await FluentActions.Awaiting(() => SetScaleAsync(double.PositiveInfinity))
                .Should().ThrowAsync<ArgumentOutOfRangeException>()
                .WithParameterName("scale");
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.ThrowIfInvalidCoordinate"/> rejects non-finite and negative values.
        /// </summary>
        [TestMethod]
        public void ThrowIfInvalidCoordinate_RejectsBadValues()
        {
            Action nan = () => AspNetCoreHeadlessBreakdanceTestBase.ThrowIfInvalidCoordinate(double.NaN, "x");
            nan.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("x");
            Action negative = () => AspNetCoreHeadlessBreakdanceTestBase.ThrowIfInvalidCoordinate(-0.1, "y");
            negative.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("y");
            AspNetCoreHeadlessBreakdanceTestBase.ThrowIfInvalidCoordinate(0, "x");
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.ThrowIfInvalidOffset"/> rejects non-finite values.
        /// </summary>
        [TestMethod]
        public void ThrowIfInvalidOffset_RejectsNonFinite()
        {
            Action nan = () => AspNetCoreHeadlessBreakdanceTestBase.ThrowIfInvalidOffset(double.NaN, "x");
            nan.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("x");
            AspNetCoreHeadlessBreakdanceTestBase.ThrowIfInvalidOffset(-10, "y");
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.TypeAsync"/> must reject a null payload.
        /// </summary>
        [TestMethod]
        public async Task TypeAsync_NullText_Throws()
        {
            await FluentActions.Awaiting(() => TypeAsync("input", null!))
                .Should().ThrowAsync<ArgumentNullException>()
                .WithParameterName("text");
        }

        /// <summary>
        /// A leading slash is an app path, including on Unix where it would otherwise be a <c>file:</c> URI.
        /// </summary>
        [TestMethod]
        public void ResolveUrl_RootRelativePath_StaysOnTheHost()
        {
            var appUrl = new Uri("http://127.0.0.1:5000/");
            AspNetCoreHeadlessBreakdanceTestBase.ResolveUrl(appUrl, "/other")
                .Should().Be(new Uri("http://127.0.0.1:5000/other"));
            AspNetCoreHeadlessBreakdanceTestBase.ResolveUrl(appUrl, "other")
                .Should().Be(new Uri("http://127.0.0.1:5000/other"));
            AspNetCoreHeadlessBreakdanceTestBase.ResolveUrl(appUrl, "https://example.com/")
                .Should().Be(new Uri("https://example.com/"));
        }

        /// <summary>
        /// <see cref="AspNetCoreHeadlessBreakdanceTestBase.UrlMatches"/> covers home, fragment, relative, and null URLs.
        /// </summary>
        [TestMethod]
        public void UrlMatches_CoversPathRules()
        {
            AspNetCoreHeadlessBreakdanceTestBase.UrlMatches(null, "/").Should().BeFalse();
            AspNetCoreHeadlessBreakdanceTestBase.UrlMatches("http://127.0.0.1:5000/", "/").Should().BeTrue();
            AspNetCoreHeadlessBreakdanceTestBase.UrlMatches("http://127.0.0.1:5000/", "").Should().BeTrue();
            AspNetCoreHeadlessBreakdanceTestBase.UrlMatches("http://127.0.0.1:5000/other", "/").Should().BeFalse();
            AspNetCoreHeadlessBreakdanceTestBase.UrlMatches("http://127.0.0.1:5000/other", "/other").Should().BeTrue();
            AspNetCoreHeadlessBreakdanceTestBase.UrlMatches("http://127.0.0.1:5000/other/extra", "other").Should().BeTrue();
            AspNetCoreHeadlessBreakdanceTestBase.UrlMatches("not-a-uri/other", "other").Should().BeTrue();
            AspNetCoreHeadlessBreakdanceTestBase.UrlMatches("not-a-uri/home", "other").Should().BeFalse();
        }

        #endregion

    }

#pragma warning restore BREAK5102

}
