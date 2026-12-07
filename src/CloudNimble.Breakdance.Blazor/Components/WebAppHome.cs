using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A minimal Razor Component with a <c>/</c> route so a Blazor Web App TestServer can serve a page without a vendor root.
    /// </summary>
    /// <example>
    /// <code>
    /// public class HomeTests : BlazorWebAppBreakdanceTestBase&lt;WebAppHome&gt;
    /// {
    ///     [TestInitialize]
    ///     public void Setup() => TestSetup();
    ///
    ///     [TestMethod]
    ///     public async Task Home_ReturnsHtml()
    ///     {
    ///         using var client = GetPageClient();
    ///         var html = await client.GetStringAsync("/");
    ///         html.Contains("Breakdance Web App");
    ///     }
    /// }
    /// </code>
    /// </example>
    [Route("/")]
    public class WebAppHome : ComponentBase
    {

        #region Private Methods

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddAttribute(1, "data-webapp", "home");
            builder.AddContent(2, "Breakdance Web App");
            builder.CloseElement();
        }

        #endregion

    }

}
