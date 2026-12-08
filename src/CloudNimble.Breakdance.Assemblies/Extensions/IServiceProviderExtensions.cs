using CloudNimble.Breakdance.Assemblies;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Microsoft.Extensions.DependencyInjection
{

    /// <summary>
    /// Provides methods that inspect the services registered with an <see cref="IServiceProvider"/>. This class cannot be
    /// inherited.
    /// </summary>
    public static class Breakdance_Assemblies_IServiceProviderExtensions
    {

        /// <summary>
        /// Gets the service descriptors registered in a container.
        /// </summary>
        /// <param name="provider">The <see cref="ServiceProvider"/> or service scope to inspect.</param>
        /// <returns>
        /// A dictionary that maps each service type to the last <see cref="ServiceDescriptor"/> registered for it.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="provider"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException"><paramref name="provider"/> is neither a <see cref="ServiceProvider"/> nor one of its scopes.</exception>
        /// <remarks>
        /// The descriptors are read from the container's private state through reflection. Adapted from
        /// <see href="https://stackoverflow.com/a/60529530/403765">this Stack Overflow answer</see>.
        /// </remarks>
        public static Dictionary<Type, ServiceDescriptor> GetAllServiceDescriptors(this IServiceProvider provider)
        {
            Ensure.ArgumentNotNull(provider, nameof(provider));

            if (provider is ServiceProvider serviceProvider)
            {
#if NET10_0_OR_GREATER
                return GetServicesFromServiceProviderEngine(serviceProvider);
#else
                var engine = serviceProvider.GetFieldValue("_engine");
                return GetServicesFromServiceProviderEngine(engine);
#endif
            }

            else if (provider.GetType().Name == "ServiceProviderEngineScope")
            {
                // A scope holds no registrations of its own, so they are read from the container that created it.
                return ((IServiceProvider)provider.GetPropertyValue("RootProvider")).GetAllServiceDescriptors();
            }

            throw new NotSupportedException($"Type '{provider.GetType()}' is not supported!");
        }

        /// <summary>
        /// Reads the service descriptors from the descriptor lookup of a container's call site factory.
        /// </summary>
        /// <param name="engine">The container, or on older versions its engine, that exposes a <c>CallSiteFactory</c> property.</param>
        /// <returns>
        /// A dictionary that maps each service type to the last <see cref="ServiceDescriptor"/> registered for it.
        /// </returns>
        private static Dictionary<Type, ServiceDescriptor> GetServicesFromServiceProviderEngine(object engine)
        {
            var result = new Dictionary<Type, ServiceDescriptor>();
            var callSiteFactory = engine.GetPropertyValue("CallSiteFactory");
            var descriptorLookup = callSiteFactory.GetFieldValue("_descriptorLookup");
            if (descriptorLookup is IDictionary dictionary)
            {
                foreach (DictionaryEntry entry in dictionary)
                {
#if NET10_0_OR_GREATER
                    result.Add((Type)entry.Key.GetPropertyValue("ServiceType"), (ServiceDescriptor)entry.Value.GetPropertyValue("Last"));
#else
                    result.Add((Type)entry.Key, (ServiceDescriptor)entry.Value.GetPropertyValue("Last"));
#endif
                }
            }

            return result;
        }

        /// <summary>
        /// Gets a log of the services registered in a container, one line per service.
        /// </summary>
        /// <param name="provider">The <see cref="ServiceProvider"/> or service scope to inspect.</param>
        /// <returns>
        /// The lifetime, service type, implementation type, and implementation factory of each service, or an empty string when
        /// none is registered.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="provider"/> is <see langword="null"/>.</exception>
        /// <exception cref="NotSupportedException"><paramref name="provider"/> is neither a <see cref="ServiceProvider"/> nor one of its scopes.</exception>
        public static string GetContainerContentsLog(this IServiceProvider provider)
        {
            Ensure.ArgumentNotNull(provider, nameof(provider));

            var dictionary = provider.GetAllServiceDescriptors();
            return dictionary.Select(c => c.Value).ToList().ToDetailedString();
        }

    }

}
