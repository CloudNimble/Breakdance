using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a probe component that reads the cascading <see cref="AuthenticationState"/>, so component vendors can verify
    /// the <see cref="BlazorBreakdanceTestBase.AddAuthorization()"/> helpers.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// AddAuthorization([new Claim(ClaimTypes.Name, "ada")]);
    /// var cut = Render&lt;AuthStatusComponent&gt;();
    /// cut.Markup.Contains("hello ada");
    /// </code>
    /// </example>
    /// <remarks>
    /// The component renders <c>hello {name}</c> for an authenticated user and <c>anonymous</c> otherwise.
    /// </remarks>
    public class AuthStatusComponent : ComponentBase
    {

        #region Properties

        /// <summary>
        /// Gets or sets the cascading authentication state.
        /// </summary>
        /// <value>
        /// The task that produces the authentication state, or <see langword="null"/> when authorization has not been added to the test context.
        /// </value>
        [CascadingParameter]
        public Task<AuthenticationState>? AuthenticationStateTask { get; set; }

        /// <summary>
        /// Gets a value that indicates whether the cascading user is authenticated.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the user is authenticated; otherwise, <see langword="false"/>.
        /// </value>
        public bool IsAuthenticated { get; private set; }

        /// <summary>
        /// Gets the name of the cascading user.
        /// </summary>
        /// <value>
        /// The user's name, or an empty string when the user is anonymous.
        /// </value>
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
