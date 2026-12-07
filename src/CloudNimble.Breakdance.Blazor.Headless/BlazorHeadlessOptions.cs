using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Singleton the root <c>App</c> component reads for <c>@rendermode</c>.
    /// Set by <see cref="BlazorHeadlessBreakdanceTestBase.UseClientAssembly{TClient}"/> before setup.
    /// </summary>
    public sealed class BlazorHeadlessOptions
    {

        /// <summary>
        /// The runtime this document should use.
        /// </summary>
        public InteractiveMode Mode { get; set; } = InteractiveMode.Server;

        /// <summary>
        /// Blazor render mode matching <see cref="Mode"/>.
        /// </summary>
        public IComponentRenderMode RootRenderMode => Mode switch
        {
            InteractiveMode.WebAssembly => Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveWebAssembly,
            InteractiveMode.Auto => Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto,
            _ => Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer
        };

    }

}
