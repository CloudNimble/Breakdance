using Microsoft.AspNetCore.Components;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// A headless Blazor test base that maps <typeparamref name="TRoot"/> as the Razor Components root.
    /// </summary>
    /// <typeparam name="TRoot">The root component, typically the test (or app) <c>App</c>.</typeparam>
    /// <example>
    /// <code>
    /// public class HomeTests : BlazorHeadlessBreakdanceTestBase&lt;App&gt; { }
    /// </code>
    /// </example>
    public class BlazorHeadlessBreakdanceTestBase<TRoot> : BlazorHeadlessBreakdanceTestBase
        where TRoot : IComponent
    {

        #region Constructors

        /// <summary>
        /// Creates a new instance and registers <typeparamref name="TRoot"/> as the host root.
        /// </summary>
        public BlazorHeadlessBreakdanceTestBase()
        {
            UseRootComponent<TRoot>();
        }

        #endregion

    }

}
