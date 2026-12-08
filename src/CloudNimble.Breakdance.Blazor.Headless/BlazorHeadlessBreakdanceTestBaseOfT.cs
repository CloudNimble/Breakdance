using Microsoft.AspNetCore.Components;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Provides a base for headless Blazor tests that maps <typeparamref name="TRoot"/> as the Razor Components root.
    /// </summary>
    /// <typeparam name="TRoot">The root component, typically the <c>App</c> of the app or the test project.</typeparam>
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
        /// Initializes a new instance of the <see cref="BlazorHeadlessBreakdanceTestBase{TRoot}"/> class and registers <typeparamref name="TRoot"/> as the root component.
        /// </summary>
        public BlazorHeadlessBreakdanceTestBase()
        {
            UseRootComponent<TRoot>();
        }

        #endregion

    }

}
