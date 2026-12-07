using Microsoft.AspNetCore.Components;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A probe component that calls <see cref="NavigationManager.NotFound"/> during initialize so a vendor can assert
    /// .NET 10 not-found handling under bUnit's navigation manager.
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
        /// The navigation manager used to signal not-found.
        /// </summary>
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
