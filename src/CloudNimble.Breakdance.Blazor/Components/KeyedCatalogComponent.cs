using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a probe component that resolves a keyed service, so component vendors can verify keyed dependency injection through Breakdance and bUnit.
    /// </summary>
    /// <typeparam name="TService">The type of the keyed service to resolve.</typeparam>
    /// <example>
    /// <code>
    /// TestSetup();
    /// BUnitTestContext.Services.AddKeyedSingleton&lt;MyCatalog&gt;(KeyedCatalogComponent&lt;MyCatalog&gt;.ServiceKey);
    /// var cut = Render&lt;KeyedCatalogComponent&lt;MyCatalog&gt;&gt;();
    /// cut.Instance.Catalog.Should().NotBeNull();
    /// </code>
    /// </example>
    /// <remarks>
    /// The component renders <c>catalog</c> when the service resolves and <c>missing</c> otherwise.
    /// </remarks>
    public class KeyedCatalogComponent<TService> : ComponentBase
        where TService : class
    {

        #region Fields

        /// <summary>
        /// Represents the service key the probe requests.
        /// </summary>
        public const string ServiceKey = "catalog";

        #endregion

        #region Properties

        /// <summary>
        /// Gets the keyed service resolved during initialization.
        /// </summary>
        /// <value>
        /// The service registered under <see cref="ServiceKey"/>, or <see langword="null"/> when none is registered.
        /// </value>
        public TService? Catalog { get; private set; }

        /// <summary>
        /// Gets or sets the service provider used to resolve the keyed service.
        /// </summary>
        /// <value>
        /// The injected <see cref="IServiceProvider"/>.
        /// </value>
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
