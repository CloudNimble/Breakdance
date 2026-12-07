using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A probe component that reads cascading <see cref="AuthenticationState"/> so a component vendor can assert
    /// Breakdance's <see cref="BlazorBreakdanceTestBase.AddAuthorization()"/> helpers.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// AddAuthorization([new Claim(ClaimTypes.Name, "ada")]);
    /// var cut = Render&lt;AuthStatusComponent&gt;();
    /// cut.Markup.Contains("hello ada");
    /// </code>
    /// </example>
    public class AuthStatusComponent : ComponentBase
    {

        #region Properties

        /// <summary>
        /// The cascading authentication state. Missing when authorization has not been added to the test context.
        /// </summary>
        [CascadingParameter]
        public Task<AuthenticationState>? AuthenticationStateTask { get; set; }

        /// <summary>
        /// Whether the cascading user is authenticated.
        /// </summary>
        public bool IsAuthenticated { get; private set; }

        /// <summary>
        /// The cascading user's name, or empty when anonymous.
        /// </summary>
        public string UserName { get; private set; } = string.Empty;

        #endregion

        #region Private Methods

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, IsAuthenticated ? $"hello {UserName}" : "anonymous");
        }

        /// <inheritdoc />
        protected override async Task OnParametersSetAsync()
        {
            if (AuthenticationStateTask is null)
            {
                IsAuthenticated = false;
                UserName = string.Empty;
                return;
            }

            var state = await AuthenticationStateTask.ConfigureAwait(false);
            IsAuthenticated = state.User.Identity?.IsAuthenticated == true;
            UserName = state.User.Identity?.Name ?? string.Empty;
        }

        #endregion

    }

}
