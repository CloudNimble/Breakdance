using Microsoft.AspNetCore.Components;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a probe component that calls <see cref="NavigationManager.NotFound"/> during initialization, so component vendors can verify
    /// .NET 10 not-found handling under the bUnit navigation manager.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// Render&lt;NotFoundComponent&gt;();
    /// </code>
    /// </example>
    public class NotFoundComponent : ComponentBase
    {

        #region Properties

        /// <summary>
        /// Gets or sets the navigation manager used to signal that the location was not found.
        /// </summary>
        /// <value>
        /// The injected <see cref="NavigationManager"/>.
        /// </value>
        [Inject]
        public NavigationManager Navigation { get; set; } = null!;

        #endregion

        #region Private Methods

        /// <inheritdoc />
        protected override void OnInitialized()
        {
            Navigation.NotFound();
        }

        #endregion

    }

}
