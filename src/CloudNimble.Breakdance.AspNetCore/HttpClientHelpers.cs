using Flurl;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloudNimble.Breakdance.AspNetCore
{

    /// <summary>
    /// Provides methods that build <see cref="HttpRequestMessage"/> instances for tests. This class cannot be inherited.
    /// </summary>
    public static class HttpClientHelpers
    {

        /// <summary>
        /// Specifies the serializer options used for request payloads when none are supplied, which omit <see langword="null"/> properties.
        /// </summary>
        /// <remarks>
        /// The implementation differs slightly between .NET versions.
        /// </remarks>
        private static readonly JsonSerializerOptions JsonSerializerDefaults = new()
        {
            // ignore all null-value properties when serializing or deserializing.
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        #region Public Methods

        /// <summary>
        /// Creates an <see cref="HttpRequestMessage"/> for a test request, with its Accept header and, for POST, PUT, and PATCH, a JSON body.
        /// </summary>
        /// <param name="httpMethod">The HTTP method of the request.</param>
        /// <param name="host">The scheme and host of the request URI. The default is <see cref="WebApiConstants.Localhost"/>; change it only if that collides with another service on the machine.</param>
        /// <param name="routePrefix">The route prefix already mapped by <c>MapRestierRoute</c> or <c>GetTestableConfiguration</c>. The default is <see cref="WebApiConstants.RoutePrefix"/>; change it only if absolutely necessary.</param>
        /// <param name="resource">The path of the resource to request, relative to <paramref name="routePrefix"/>. The default is an empty string.</param>
        /// <param name="acceptHeader">The media type to accept and to send the body as. The default is <see cref="WebApiConstants.DefaultAcceptHeader"/>.</param>
        /// <param name="payload">The object to serialize as the request body, or <see langword="null"/> for no body. It is used only when the method starts with "P".</param>
        /// <param name="jsonSerializerSettings">The options used to serialize <paramref name="payload"/>, or <see langword="null"/> to omit <see langword="null"/> properties.</param>
        /// <returns>
        /// A request ready to send through an <see cref="HttpClient"/> configured for the test.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="httpMethod"/> is <see langword="null"/>.
        /// </exception>
        public static HttpRequestMessage GetTestableHttpRequestMessage(HttpMethod httpMethod, string host = WebApiConstants.Localhost, string routePrefix = WebApiConstants.RoutePrefix,
            string resource = "", string acceptHeader = WebApiConstants.DefaultAcceptHeader, object payload = null, JsonSerializerOptions jsonSerializerSettings = null)
        {
            ArgumentNullException.ThrowIfNull(httpMethod, nameof(httpMethod));

            // RWM: Using Url.Combine from Flurl, thanks to https://stackoverflow.com/a/23438417
            var request = new HttpRequestMessage(httpMethod, Url.Combine(host, routePrefix, resource));
            request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse(acceptHeader));
            if (httpMethod.Method.StartsWith("P") && payload != null)
            {
                request.Content = new StringContent(JsonSerializer.Serialize(payload, jsonSerializerSettings ?? JsonSerializerDefaults), Encoding.UTF8, acceptHeader);
            }

            return request;
        }

        #endregion

    }

}
