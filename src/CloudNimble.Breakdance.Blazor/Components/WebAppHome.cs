using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a minimal Razor component routed at <c>/</c>, so a Blazor Web App test server can serve a page without a root component of its own.
    /// </summary>
    /// <example>
    /// <code>
    /// public class HomeTests : BlazorWebAppBreakdanceTestBase&lt;WebAppHome&gt;
    /// {
    ///     [TestInitialize]
    ///     public void Setup() =&gt; TestSetup();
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
    /// <remarks>
    /// The component renders <c>&lt;p data-webapp="home"&gt;Breakdance Web App&lt;/p&gt;</c>.
    /// </remarks>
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
