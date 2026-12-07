using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A probe component that injects a keyed service so a vendor can assert keyed DI through Breakdance and bUnit.
    /// </summary>
    /// <typeparam name="TService">The keyed service type to inject.</typeparam>
    /// <example>
    /// <code>
    /// TestSetup();
    /// BUnitTestContext.Services.AddKeyedSingleton&lt;MyCatalog&gt;(KeyedCatalogComponent&lt;MyCatalog&gt;.ServiceKey);
    /// var cut = Render&lt;KeyedCatalogComponent&lt;MyCatalog&gt;&gt;();
    /// cut.Instance.Catalog != null;
    /// </code>
    /// </example>
    public class KeyedCatalogComponent<TService> : ComponentBase
        where TService : class
    {

        #region Fields

        /// <summary>
        /// The service key this probe requests.
        /// </summary>
        public const string ServiceKey = "catalog";

        #endregion

        #region Properties

        /// <summary>
        /// The keyed service, or <see langword="null"/> when the key is not registered.
        /// </summary>
        public TService? Catalog { get; private set; }

        /// <summary>
        /// The service provider used to resolve the keyed catalog.
        /// </summary>
        [Inject]
        public IServiceProvider Services { get; set; } = null!;

        #endregion

        #region Private Methods

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, Catalog is null ? "missing" : "catalog");
        }

        /// <inheritdoc />
        protected override void OnInitialized()
        {
            Catalog = Services.GetKeyedService<TService>(ServiceKey);
        }

        #endregion

    }

}
