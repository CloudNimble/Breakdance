using Microsoft.AspNetCore.Components;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a probe component that calls <see cref="NavigationManager.NavigateTo(string, NavigationOptions)"/> during initialization,
    /// so component vendors can verify enhanced navigation against a full-page load.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// Render&lt;NavigateToComponent&gt;(p =&gt; p.Add(c =&gt; c.ForceLoad, true));
    /// LastNavigation.Options.ForceLoad.Should().BeTrue();
    /// </code>
    /// </example>
    public class NavigateToComponent : ComponentBase
    {

        #region Fields

        /// <summary>
        /// Represents the URI the probe navigates to when <see cref="Uri"/> is not set.
        /// </summary>
        public const string DefaultUri = "/target";

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets a value that indicates whether the navigation bypasses enhanced navigation and forces a full-page load.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to force a full-page load; otherwise, <see langword="false"/>. The default is <see langword="false"/>.
        /// </value>
        [Parameter]
        public bool ForceLoad { get; set; }

        /// <summary>
        /// Gets or sets the state stored on the history entry for the navigation.
        /// </summary>
        /// <value>
        /// The history entry state, or <see langword="null"/> for none. The default is <see langword="null"/>.
        /// </value>
        [Parameter]
        public string? HistoryEntryState { get; set; }

        /// <summary>
        /// Gets or sets the navigation manager used to navigate.
        /// </summary>
        /// <value>
        /// The injected <see cref="NavigationManager"/>.
        /// </value>
        [Inject]
        public NavigationManager Navigation { get; set; } = null!;

        /// <summary>
        /// Gets or sets a value that indicates whether the navigation replaces the current history entry instead of adding one.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to replace the current entry; otherwise, <see langword="false"/>. The default is <see langword="false"/>.
        /// </value>
        [Parameter]
        public bool ReplaceHistoryEntry { get; set; }

        /// <summary>
        /// Gets or sets the destination URI.
        /// </summary>
        /// <value>
        /// The URI to navigate to. The default is <see cref="DefaultUri"/>.
        /// </value>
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
