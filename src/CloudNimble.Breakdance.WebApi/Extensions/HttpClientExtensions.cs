using CloudNimble.Breakdance.WebApi;
using CloudNimble.EasyAF.Core;
using Newtonsoft.Json;
using System.Threading.Tasks;

namespace System.Net.Http
{

    /// <summary>
    /// Provides methods that make <see cref="HttpClient"/> a little more test-friendly. This class cannot be inherited.
    /// </summary>
    public static class Breakdance_WebApi_HttpClientExtensions
    {

        /// <summary>
        /// Asynchronously creates an <see cref="HttpRequestMessage"/> for the specified test request and sends it through the
        /// client.
        /// </summary>
        /// <param name="httpClient">The client that sends the request.</param>
        /// <param name="httpMethod">The HTTP method of the request.</param>
        /// <param name="host">The host to send the request to. The default is <see cref="WebApiConstants.Localhost"/> (<c>http://localhost/</c>); change it only if that collides with other services running on the local machine.</param>
        /// <param name="routePrefix">The route prefix already mapped in <c>MapRestierRoute</c> or <see cref="WebApiTestHelpers.GetTestableConfiguration"/>. The default is <see cref="WebApiConstants.RoutePrefix"/> (<c>api/tests/</c>); change it only if absolutely necessary.</param>
        /// <param name="resource">The resource on the API to request, or <see langword="null"/> for the route prefix itself.</param>
        /// <param name="acceptHeader">The media types to accept, also used as the content type of <paramref name="payload"/>. The default is <see cref="WebApiConstants.DefaultAcceptHeader"/> (<c>application/json</c>).</param>
        /// <param name="payload">The object serialized to JSON as the request body for a method that starts with "P", such as POST, PUT, or PATCH, or <see langword="null"/> for no body.</param>
        /// <param name="jsonSerializerSettings">The settings used to serialize <paramref name="payload"/>, or <see langword="null"/> to ignore <see langword="null"/> values and write dates as <c>yyyy-MM-ddTHH:mm:ssZ</c>.</param>
        /// <returns>
        /// A task object that, when awaited, produces the response to the request.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="httpClient"/> or <paramref name="httpMethod"/> is <see langword="null"/>.</exception>
        /// <example>
        /// This sample shows the simplest way to create a testable <see cref="HttpClient"/> and execute a test request, using MSTest and FluentAssertions.
        /// <code>
        /// [TestClass]
        /// public class ApiTests
        /// {
        ///     [TestMethod]
        ///     public async Task TestApi_Companies_ReturnsResults()
        ///     {
        ///         var httpClient = WebApiTestHelpers.GetTestableHttpClient();
        ///         var result = await httpClient.ExecuteTestRequest(HttpMethod.Get, resource: "/Companies");
        ///         result.Should().NotBeNull();
        ///         result.StatusCode.Should().Be(HttpStatusCode.OK);
        ///         var content = await result.Content.ReadAsStringAsync();
        ///         content.Should().NotBeNullOrWhiteSpace();
        ///     }
        /// }
        /// </code>
        /// </example>
        public static async Task<HttpResponseMessage> ExecuteTestRequest(this HttpClient httpClient, HttpMethod httpMethod, string host = WebApiConstants.Localhost, 
            string routePrefix = WebApiConstants.RoutePrefix, string resource = null, string acceptHeader = WebApiConstants.DefaultAcceptHeader, object payload = null, 
            JsonSerializerSettings jsonSerializerSettings = null)
        {
            Ensure.ArgumentNotNull(httpClient, nameof(httpClient));

            var request = HttpClientHelpers.GetTestableHttpRequestMessage(httpMethod, host, routePrefix, resource, acceptHeader, payload, jsonSerializerSettings);
            return await httpClient.SendAsync(request).ConfigureAwait(false);
        }

    }

}