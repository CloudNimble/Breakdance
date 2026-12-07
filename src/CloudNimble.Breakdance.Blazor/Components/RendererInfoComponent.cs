using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A probe component that writes <see cref="ComponentBase.RendererInfo"/> so a vendor can assert interactive vs
    /// static SSR branches.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// SetRendererInfo("Static", isInteractive: false);
    /// var cut = Render&lt;RendererInfoComponent&gt;();
    /// cut.Markup == "static";
    /// </code>
    /// </example>
    public class RendererInfoComponent : ComponentBase
    {

        #region Private Methods

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, RendererInfo.IsInteractive ? "interactive" : "static");
        }

        #endregion

    }

}
