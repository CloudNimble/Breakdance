#if NET10_0_OR_GREATER
using System.Net.Http;

namespace CloudNimble.Breakdance.AspNetCore
#else
namespace CloudNimble.Breakdance.WebApi
#endif
{

    /// <summary>
    /// Provides the constants Breakdance.WebApi uses to simplify the configuration of test runs. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// Since unit testing a WebApi should not require knowledge of a *specific* endpoint Url to execute (that's required in *integration* testing),
    /// these constants allow the test to run in a way that abstracts the details of configuring the API away from the developer. That allows the
    /// developer to focus on what is being tested, not on messing with configuration.
    /// </remarks>
    public static class WebApiConstants
    {

        /// <summary>
        /// Specifies the Accept HTTP header required for JSON payloads.
        /// </summary>
        public const string DefaultAcceptHeader = "application/json";

        /// <summary>
        /// Specifies the default testing HTTP host.
        /// </summary>
        public const string Localhost = "http://localhost/";

        /// <summary>
        /// Specifies the default prefix that should be appended to the host to route the request to the API.
        /// </summary>
        /// <remarks>
        /// The value ends with a slash so that <c>HttpClient.BaseAddress</c> works with relative URLs; see
        /// <see href="https://stackoverflow.com/a/23438417">this Stack Overflow answer</see>.
        /// </remarks>
        public const string RoutePrefix = "api/tests/";

        /// <summary>
        /// Specifies the default name of the route in the ASP.NET route dictionary.
        /// </summary>
        public const string RouteName = "api/tests";

    }

}