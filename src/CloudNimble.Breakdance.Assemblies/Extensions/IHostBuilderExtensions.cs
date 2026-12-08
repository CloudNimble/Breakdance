using CloudNimble.Breakdance.Assemblies;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Microsoft.Extensions.DependencyInjection
{

    /// <summary>
    /// Provides methods that inspect the services registered with an <see cref="IHostBuilder"/>. This class cannot be inherited.
    /// </summary>
    public static class Breakdance_Assemblies_IHostBuilderExtensions
    {

        /// <summary>
        /// Gets the service descriptors registered in the container of a built host.
        /// </summary>
        /// <param name="builder">The host builder whose host has been built.</param>
        /// <returns>
        /// A dictionary that maps each service type to the last <see cref="ServiceDescriptor"/> registered for it.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">The host of <paramref name="builder"/> has not been built.</exception>
        /// <exception cref="NotSupportedException"><paramref name="builder"/> is not a <see cref="HostBuilder"/>.</exception>
        /// <remarks>
        /// The descriptors are read from the container's private state through reflection. Adapted from
        /// <see href="https://stackoverflow.com/a/60529530/403765">this Stack Overflow answer</see>.
        /// </remarks>
        public static Dictionary<Type, ServiceDescriptor> GetAllServiceDescriptors(this IHostBuilder builder)
        {
            Ensure.ArgumentNotNull(builder, nameof(builder));

            if (builder is HostBuilder hostBuilder)
            {
                var appServices = hostBuilder.GetFieldValue("_appServices") as IServiceProvider
                    ?? throw new InvalidOperationException("The host has not been built, so its container does not exist. Call Build() on the host builder first.");

                return appServices.GetAllServiceDescriptors();
            }

            throw new NotSupportedException($"Type '{builder.GetType()}' is not supported!");
        }

        /// <summary>
        /// Gets a log of the services registered in the container of a built host, one line per service.
        /// </summary>
        /// <param name="hostBuilder">The host builder whose host has been built.</param>
        /// <returns>
        /// The lifetime, service type, implementation type, and implementation factory of each service, or an empty string when
        /// none is registered.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="hostBuilder"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">The host of <paramref name="hostBuilder"/> has not been built.</exception>
        /// <exception cref="NotSupportedException"><paramref name="hostBuilder"/> is not a <see cref="HostBuilder"/>.</exception>
        public static string GetContainerContentsLog(this IHostBuilder hostBuilder)
        {
            Ensure.ArgumentNotNull(hostBuilder, nameof(hostBuilder));

            var dictionary = hostBuilder.GetAllServiceDescriptors();
            return dictionary.Select(c => c.Value).ToList().ToDetailedString();
        }

    }

}
