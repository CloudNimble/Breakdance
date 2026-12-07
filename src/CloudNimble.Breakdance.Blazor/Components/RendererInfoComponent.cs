using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a probe component that renders whether <see cref="ComponentBase.RendererInfo"/> is interactive, so component vendors can verify
    /// interactive and static server-side rendering branches.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// SetRendererInfo("Static", isInteractive: false);
    /// var cut = Render&lt;RendererInfoComponent&gt;();
    /// cut.Markup.Should().Be("static");
    /// </code>
    /// </example>
    /// <remarks>
    /// The component renders <c>interactive</c> or <c>static</c>.
    /// </remarks>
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
