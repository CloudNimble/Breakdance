using CloudNimble.EasyAF.Core;
using Flurl;
using Newtonsoft.Json;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;

namespace CloudNimble.Breakdance.WebApi
{

    /// <summary>
    /// Provides methods that create HTTP requests for testing an API in memory. This class cannot be inherited.
    /// </summary>
    public static class HttpClientHelpers
    {

        #region Private Properties

        private static readonly JsonSerializerSettings JsonSerializerDefaults = new JsonSerializerSettings
        {
            NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore,
            DateFormatString = "yyyy-MM-ddTHH:mm:ssZ",
        };

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets an <see cref="HttpRequestMessage"/> configured to make a test request.
        /// </summary>
        /// <param name="httpMethod">The HTTP method of the request.</param>
        /// <param name="host">The host to send the request to. The default is <see cref="WebApiConstants.Localhost"/> (<c>http://localhost/</c>); change it only if that collides with other services running on the local machine.</param>
        /// <param name="routePrefix">The route prefix already mapped in <c>MapRestierRoute</c> or <see cref="WebApiTestHelpers.GetTestableConfiguration"/>. The default is <see cref="WebApiConstants.RoutePrefix"/> (<c>api/tests/</c>); change it only if absolutely necessary.</param>
        /// <param name="resource">The resource on the API to request. The default is an empty string.</param>
        /// <param name="acceptHeader">The media types to accept, also used as the content type of <paramref name="payload"/>. The default is <see cref="WebApiConstants.DefaultAcceptHeader"/> (<c>application/json</c>).</param>
        /// <param name="payload">The object serialized to JSON as the request body for a method that starts with "P", such as POST, PUT, or PATCH, or <see langword="null"/> for no body.</param>
        /// <param name="jsonSerializerSettings">The settings used to serialize <paramref name="payload"/>, or <see langword="null"/> to ignore <see langword="null"/> values and write dates as <c>yyyy-MM-ddTHH:mm:ssZ</c>.</param>
        /// <returns>
        /// An <see cref="HttpRequestMessage"/> that is ready to be sent through an <see cref="HttpClient"/> configured for the test.
        /// </returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="httpMethod"/> is <see langword="null"/>.</exception>
        public static HttpRequestMessage GetTestableHttpRequestMessage(HttpMethod httpMethod, string host = WebApiConstants.Localhost, string routePrefix = WebApiConstants.RoutePrefix, 
            string resource = "", string acceptHeader = WebApiConstants.DefaultAcceptHeader, object payload = null, JsonSerializerSettings jsonSerializerSettings = null)
        {
            Ensure.ArgumentNotNull(httpMethod, nameof(httpMethod));

            // RWM: Using Url.Combine from Flurl, thanks to https://stackoverflow.com/a/23438417
            var request = new HttpRequestMessage(httpMethod, Url.Combine(host, routePrefix, resource));
            request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse(acceptHeader));
            if (httpMethod.Method.StartsWith("P") && payload != null)
            {
                request.Content = new StringContent(JsonConvert.SerializeObject(payload, jsonSerializerSettings ?? JsonSerializerDefaults), Encoding.UTF8, acceptHeader);
            }

            return request;
        }

        #endregion

    }

}