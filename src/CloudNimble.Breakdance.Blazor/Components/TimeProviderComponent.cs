using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using System;
using System.Globalization;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a probe component that renders <see cref="TimeProvider.GetUtcNow"/>, so component vendors can verify a test clock.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// SetTimeProvider(TimeProvider.System);
    /// var cut = Render&lt;TimeProviderComponent&gt;();
    /// </code>
    /// </example>
    /// <remarks>
    /// The component renders the current UTC time in the round-trip (<c>O</c>) format, using the invariant culture.
    /// </remarks>
    public class TimeProviderComponent : ComponentBase
    {

        #region Properties

        /// <summary>
        /// Gets or sets the clock the component reads.
        /// </summary>
        /// <value>
        /// The <see cref="TimeProvider"/> injected from the bUnit container or the test host.
        /// </value>
        [Inject]
        public TimeProvider Clock { get; set; } = null!;

        #endregion

        #region Private Methods

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, Clock.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        }

        #endregion

    }

}
