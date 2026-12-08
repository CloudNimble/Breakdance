using System.Net.Http;

namespace System.Web.Http
{

    /// <summary>
    /// Provides methods that make <see cref="HttpConfiguration"/> a little more test-friendly. This class cannot be inherited.
    /// </summary>
    public static class Breakdance_WebApi_HttpConfigurationExtensions
    {

        /// <summary>
        /// Creates a new <see cref="HttpServer"/> for a configuration and returns a new <see cref="HttpClient"/> that sends
        /// requests to it.
        /// </summary>
        /// <param name="config">The configuration of the in-memory <see cref="HttpServer"/>. Its <see cref="HttpConfiguration.IncludeErrorDetailPolicy"/> is set to <see cref="IncludeErrorDetailPolicy.Always"/>.</param>
        /// <returns>
        /// An <see cref="HttpClient"/> bound to an <see cref="HttpServer"/>, so developers don't have to manually configure all of
        /// the elements required to successfully test the API.
        /// </returns>
        /// <remarks>
        /// Each call creates a new client, because a test run may test several APIs.
        /// </remarks>
        public static HttpClient GetTestableHttpClient(this HttpConfiguration config)
        {
            //RWM: You may be compelled to think that we should track a static instance of HttpClient. And that would be normal. but because someone could
            //     test different APIs in the same test run, we can't.
            //     Maybe at some point we get smart and put them in a static dictionary and do lookups. But today is not that day.
#pragma warning disable CA1062 // Validate arguments of public methods
            config.IncludeErrorDetailPolicy = IncludeErrorDetailPolicy.Always;
#pragma warning restore CA1062 // Validate arguments of public methods
            return new HttpClient(config.GetTestableHttpServer());
        }

        /// <summary>
        /// Gets a new <see cref="HttpServer"/> for a configuration, suitable for use in unit tests.
        /// </summary>
        /// <param name="config">The configuration of the server.</param>
        /// <returns>
        /// A new <see cref="HttpServer"/> whose inner handler follows HTTP redirects automatically.
        /// </returns>
        public static HttpServer GetTestableHttpServer(this HttpConfiguration config)
        {
            return new HttpServer(config)
            {
                InnerHandler = new HttpClientHandler
                {
                    AllowAutoRedirect = true
                }
            };
        }

    }
}
