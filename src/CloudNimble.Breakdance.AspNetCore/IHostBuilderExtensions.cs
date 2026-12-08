using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using System;

namespace Microsoft.Extensions.Hosting
{

    /// <summary>
    /// Provides the web-specific <c>Configure</c> and <c>UseStartup</c> methods on <see cref="IHostBuilder"/>, so tests written against
    /// <see cref="IWebHostBuilder"/> move to the generic host unchanged. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// <c>ConfigureServices</c> is not repeated here; <see cref="HostingHostBuilderExtensions"/> already provides it.
    /// </remarks>
    public static class BreakdanceHostBuilderExtensions
    {

        /// <summary>
        /// Configures the request pipeline of the web host by calling <c>IWebHostBuilder.Configure</c> inside <c>ConfigureWebHost</c>.
        /// </summary>
        /// <param name="builder">The host builder to configure.</param>
        /// <param name="configure">A delegate that configures the request pipeline on the <see cref="IApplicationBuilder"/>.</param>
        /// <returns>
        /// The same <paramref name="builder"/>, so calls can be chained.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="builder"/> is <see langword="null"/>.
        /// -or-
        /// <paramref name="configure"/> is <see langword="null"/>.
        /// </exception>
        public static IHostBuilder Configure(this IHostBuilder builder, Action<IApplicationBuilder> configure)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (configure == null) throw new ArgumentNullException(nameof(configure));

            return builder.ConfigureWebHost(webBuilder => webBuilder.Configure(configure));
        }

        /// <summary>
        /// Registers the startup class of the web host by calling <c>UseStartup</c> inside <c>ConfigureWebHost</c>.
        /// </summary>
        /// <typeparam name="TStartup">The startup class whose <c>ConfigureServices</c> and <c>Configure</c> methods configure the web host.</typeparam>
        /// <param name="builder">The host builder to configure.</param>
        /// <returns>
        /// The same <paramref name="builder"/>, so calls can be chained.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="builder"/> is <see langword="null"/>.
        /// </exception>
        public static IHostBuilder UseStartup<TStartup>(this IHostBuilder builder) where TStartup : class
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));

            return builder.ConfigureWebHost(webBuilder => webBuilder.UseStartup<TStartup>());
        }

    }

}
