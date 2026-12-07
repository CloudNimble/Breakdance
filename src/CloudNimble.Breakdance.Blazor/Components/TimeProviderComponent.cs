using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using System;
using System.Globalization;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A probe component that renders <see cref="TimeProvider.GetUtcNow"/> so a vendor can assert a test clock.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// SetTimeProvider(TimeProvider.System);
    /// var cut = Render&lt;TimeProviderComponent&gt;();
    /// </code>
    /// </example>
    public class TimeProviderComponent : ComponentBase
    {

        #region Properties

        /// <summary>
        /// The clock injected from the test host or bUnit container.
        /// </summary>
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
