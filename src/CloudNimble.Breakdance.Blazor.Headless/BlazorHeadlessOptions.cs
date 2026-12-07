using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Represents the options, registered as a singleton, that the root <c>App</c> component reads to choose its <c>@rendermode</c>. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// @inject BlazorHeadlessOptions Options
    /// &lt;Routes @rendermode="Options.RootRenderMode" /&gt;
    /// </code>
    /// </example>
    /// <remarks>
    /// <see cref="BlazorHeadlessBreakdanceTestBase.UseClientAssembly{TClient}"/> sets <see cref="Mode"/> before setup.
    /// </remarks>
    public sealed class BlazorHeadlessOptions
    {

        /// <summary>
        /// Gets or sets the interactive runtime the document uses.
        /// </summary>
        /// <value>
        /// One of the enumeration values that specifies the runtime. The default is <see cref="InteractiveMode.Server"/>.
        /// </value>
        public InteractiveMode Mode { get; set; } = InteractiveMode.Server;

        /// <summary>
        /// Gets the Blazor render mode that matches <see cref="Mode"/>.
        /// </summary>
        /// <value>
        /// <see cref="RenderMode.InteractiveServer"/>, <see cref="RenderMode.InteractiveWebAssembly"/>, or <see cref="RenderMode.InteractiveAuto"/>.
        /// </value>
        public IComponentRenderMode RootRenderMode => Mode switch
        {
            InteractiveMode.WebAssembly => Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveWebAssembly,
            InteractiveMode.Auto => Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto,
            _ => Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer
        };

    }

}
