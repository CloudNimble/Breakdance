using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A probe component that calls <see cref="IJSRuntime.InvokeConstructorAsync(string, object[])"/> on first render
    /// so a vendor can assert bUnit JSInterop against .NET 10 constructor interop.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// var cut = Render&lt;JsConstructorComponent&gt;();
    /// JSInterop.VerifyInvoke(JsConstructorComponent.ConstructorIdentifier);
    /// </code>
    /// </example>
    public class JsConstructorComponent : ComponentBase
    {

        #region Fields

        /// <summary>
        /// The JavaScript constructor identifier this probe invokes.
        /// </summary>
        public const string ConstructorIdentifier = "Map";

        #endregion

        #region Properties

        /// <summary>
        /// The object reference returned by the constructor call, or <see langword="null"/> if the call was skipped or disconnected.
        /// </summary>
        public IJSObjectReference? Created { get; private set; }

        /// <summary>
        /// The JS runtime used to invoke the constructor.
        /// </summary>
        [Inject]
        public IJSRuntime JS { get; set; } = null!;

        #endregion

        #region Private Methods

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, Created is null ? "none" : "created");
        }

        /// <inheritdoc />
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (!firstRender)
            {
                return;
            }

            try
            {
                Created = await JS.InvokeConstructorAsync(ConstructorIdentifier).ConfigureAwait(false);
            }
            catch (JSDisconnectedException)
            {
                Created = null;
            }
        }

        #endregion

    }

}
