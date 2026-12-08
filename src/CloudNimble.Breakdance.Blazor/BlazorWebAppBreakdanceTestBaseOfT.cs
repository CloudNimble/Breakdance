using Microsoft.AspNetCore.Components;

namespace CloudNimble.Breakdance.Blazor
{

    /// <summary>
    /// Provides a base for Blazor Web App tests that maps <typeparamref name="TRoot"/> as the Razor Components root.
    /// </summary>
    /// <typeparam name="TRoot">The root component for <see cref="Microsoft.AspNetCore.Builder.RazorComponentsEndpointRouteBuilderExtensions.MapRazorComponents{TRoot}"/>.</typeparam>
    /// <example>
    /// <code>
    /// public class HomeTests : BlazorWebAppBreakdanceTestBase&lt;WebAppHome&gt; { }
    /// </code>
    /// </example>
    public class BlazorWebAppBreakdanceTestBase<TRoot> : BlazorWebAppBreakdanceTestBase
        where TRoot : IComponent
    {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BlazorWebAppBreakdanceTestBase{TRoot}"/> class and maps <typeparamref name="TRoot"/> through
        /// <see cref="BlazorWebAppBreakdanceTestBase.AddRazorComponents{TRoot}"/> with its defaults.
        /// </summary>
        public BlazorWebAppBreakdanceTestBase()
        {
            AddRazorComponents<TRoot>();
        }

        #endregion

    }

}
