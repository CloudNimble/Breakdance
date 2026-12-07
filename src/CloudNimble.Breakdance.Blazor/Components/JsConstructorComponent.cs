using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a probe component that calls <see cref="IJSRuntime.InvokeConstructorAsync(string, object[])"/> on first render,
    /// so component vendors can verify bUnit JavaScript interop against .NET 10 constructor interop.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// var cut = Render&lt;JsConstructorComponent&gt;();
    /// JSInterop.VerifyInvoke(JsConstructorComponent.ConstructorIdentifier);
    /// </code>
    /// </example>
    /// <remarks>
    /// The component renders <c>created</c> once the constructor call returns a reference and <c>none</c> before that.
    /// </remarks>
    public class JsConstructorComponent : ComponentBase
    {

        #region Fields

        /// <summary>
        /// Represents the identifier of the JavaScript constructor the probe invokes.
        /// </summary>
        public const string ConstructorIdentifier = "Map";

        #endregion

        #region Properties

        /// <summary>
        /// Gets the object reference returned by the constructor call.
        /// </summary>
        /// <value>
        /// The reference, or <see langword="null"/> if the call has not run or the JavaScript runtime was disconnected.
        /// </value>
        public IJSObjectReference? Created { get; private set; }

        /// <summary>
        /// Gets or sets the JavaScript runtime used to invoke the constructor.
        /// </summary>
        /// <value>
        /// The injected <see cref="IJSRuntime"/>.
        /// </value>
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
