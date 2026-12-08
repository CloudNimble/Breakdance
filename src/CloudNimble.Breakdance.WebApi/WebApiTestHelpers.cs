using System.Net.Http;
using System.Web.Http;

namespace CloudNimble.Breakdance.WebApi
{

    /// <summary>
    /// Provides methods that create ASP.NET Web API runtime components for unit testing. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// See WebApiTestHelperTests.cs for more examples of how to use these methods.
    /// </remarks>
    public static class WebApiTestHelpers
    {

        /// <summary>
        /// Gets a new <see cref="HttpConfiguration"/> that maps attribute routes, suitable for use in unit tests.
        /// </summary>
        /// <returns>
        /// A new <see cref="HttpConfiguration"/> instance.
        /// </returns>
        public static HttpConfiguration GetTestableConfiguration()
        {
            var config = new HttpConfiguration();
            config.MapHttpAttributeRoutes();
            return config;
        }

        /// <summary>
        /// Gets a new <see cref="HttpServer"/> for a configuration that maps attribute routes, suitable for use in unit tests.
        /// </summary>
        /// <returns>
        /// A new <see cref="HttpServer"/> instance.
        /// </returns>
        public static HttpServer GetTestableHttpServer()
        {
            return GetTestableConfiguration().GetTestableHttpServer();
        }

        /// <summary>
        /// Gets a new <see cref="HttpClient"/> bound to an in-memory server for a configuration that maps attribute routes,
        /// suitable for use in unit tests.
        /// </summary>
        /// <returns>
        /// A new <see cref="HttpClient"/> instance.
        /// </returns>
        public static HttpClient GetTestableHttpClient()
        {
            return GetTestableConfiguration().GetTestableHttpClient();
        }

    }

}