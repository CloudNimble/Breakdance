using Microsoft.AspNetCore.Components;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A probe component that calls <see cref="NavigationManager.NavigateTo(string, NavigationOptions)"/> during initialize
    /// so a vendor can assert enhanced navigation versus a full-page load.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// Render&lt;NavigateToComponent&gt;(p =&gt; p.Add(c =&gt; c.ForceLoad, true));
    /// LastNavigation.Options.ForceLoad;
    /// </code>
    /// </example>
    public class NavigateToComponent : ComponentBase
    {

        #region Fields

        /// <summary>
        /// The URI this probe navigates to when <see cref="Uri"/> is not set.
        /// </summary>
        public const string DefaultUri = "/target";

        #endregion

        #region Properties

        /// <summary>
        /// When <see langword="true"/>, bypasses enhanced navigation and forces a full-page load.
        /// </summary>
        [Parameter]
        public bool ForceLoad { get; set; }

        /// <summary>
        /// State stored on the history entry for this navigation.
        /// </summary>
        [Parameter]
        public string? HistoryEntryState { get; set; }

        /// <summary>
        /// The navigation manager used to navigate.
        /// </summary>
        [Inject]
        public NavigationManager Navigation { get; set; } = null!;

        /// <summary>
        /// When <see langword="true"/>, replaces the current history entry instead of pushing a new one.
        /// </summary>
        [Parameter]
        public bool ReplaceHistoryEntry { get; set; }

        /// <summary>
        /// The destination URI.
        /// </summary>
        [Parameter]
        public string Uri { get; set; } = DefaultUri;

        #endregion

        #region Private Methods

        /// <inheritdoc />
        protected override void OnInitialized()
        {
            Navigation.NavigateTo(Uri, new NavigationOptions
            {
                ForceLoad = ForceLoad,
                HistoryEntryState = HistoryEntryState,
                ReplaceHistoryEntry = ReplaceHistoryEntry
            });
        }

        #endregion

    }

}
