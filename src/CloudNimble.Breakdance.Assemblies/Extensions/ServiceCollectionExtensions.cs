using CloudNimble.Breakdance.Assemblies;
using Microsoft.Extensions.Hosting;
using System.Linq;

namespace Microsoft.Extensions.DependencyInjection
{

    /// <summary>
    /// Provides methods that inspect the services registered in a <see cref="ServiceCollection"/>. This class cannot be
    /// inherited.
    /// </summary>
    public static class Breakdance_Assemblies_ServiceCollectionExtensions
    {

        /// <summary>
        /// Gets a log of the services registered in a collection, one line per service.
        /// </summary>
        /// <param name="collection">The collection to inspect.</param>
        /// <returns>
        /// The lifetime, service type, implementation type, and implementation factory of each service, or an empty string when
        /// none is registered.
        /// </returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="collection"/> is <see langword="null"/>.</exception>
        /// <remarks>
        /// To log the services of a host that has been built, use
        /// <see cref="Breakdance_Assemblies_IHostBuilderExtensions.GetContainerContentsLog(IHostBuilder)"/>.
        /// </remarks>
        public static string GetContainerContentsLog(this ServiceCollection collection)
        {
            Ensure.ArgumentNotNull(collection, nameof(collection));

            return collection.ToList().ToDetailedString();
        }

    }

}
