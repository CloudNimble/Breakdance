using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Provides assertions for HTTP responses that check more than the status code. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// var response = await httpClient.SendAsync(request);
    ///
    /// // Validate response meets common API expectations
    /// await DotHttpAssertions.AssertValidResponseAsync(response);
    ///
    /// // Or with custom options
    /// await DotHttpAssertions.AssertValidResponseAsync(response,
    ///     checkStatusCode: true,
    ///     checkContentType: true,
    ///     checkBodyForErrors: true);
    /// </code>
    /// </example>
    /// <remarks>
    /// The assertions catch common API failures that a status code hides, such as a <c>200 OK</c> response
    /// whose body carries an error payload. Each failure throws <see cref="DotHttpAssertionException"/>.
    /// </remarks>
    public static class DotHttpAssertions
    {

        #region Constants

        /// <summary>
        /// Specifies the default number of body characters that a failure message includes.
        /// </summary>
        public const int DefaultMaxBodyPreviewLength = 500;

        #endregion

        #region Public Methods

        /// <summary>
        /// Asynchronously asserts that the response body contains the specified text.
        /// </summary>
        /// <param name="response">The HTTP response to check.</param>
        /// <param name="expectedText">The text that the body must contain. The comparison is ordinal and case-sensitive.</param>
        /// <param name="maxBodyPreviewLength">The number of body characters to include in the failure message. The default is <see cref="DefaultMaxBodyPreviewLength"/>.</param>
        /// <returns>
        /// A task that represents the asynchronous assertion.
        /// </returns>
        /// <exception cref="DotHttpAssertionException">
        /// The body does not contain <paramref name="expectedText"/>. This exception is stored into the returned task.
        /// </exception>
        /// <example>
        /// <code>
        /// await DotHttpAssertions.AssertBodyContainsAsync(response, "\"success\":true");
        /// </code>
        /// </example>
        public static async Task AssertBodyContainsAsync(HttpResponseMessage response, string expectedText, int maxBodyPreviewLength = DefaultMaxBodyPreviewLength)
        {
            // On .NET Framework 4.8, Content may be null
            var body = response.Content != null
                ? await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                : string.Empty;

            if (!body.Contains(expectedText))
            {
                throw new DotHttpAssertionException(
                    $"Expected response body to contain '{expectedText}' but it was not found. " +
                    $"Body preview: {Truncate(body, maxBodyPreviewLength)}");
            }
        }

        /// <summary>
        /// Asserts that the media type of the response <c>Content-Type</c> header matches the expected value.
        /// </summary>
        /// <param name="response">The HTTP response to check.</param>
        /// <param name="expectedContentType">The expected media type, such as <c>application/json</c>. The comparison ignores case.</param>
        /// <exception cref="DotHttpAssertionException">
        /// The response has no <c>Content-Type</c> header.
        /// -or-
        /// The media type does not match <paramref name="expectedContentType"/>.
        /// </exception>
        /// <example>
        /// <code>
        /// DotHttpAssertions.AssertContentType(response, "application/json");
        /// </code>
        /// </example>
        public static void AssertContentType(HttpResponseMessage response, string expectedContentType)
        {
            var actualContentType = response.Content?.Headers?.ContentType?.MediaType;

            if (actualContentType is null)
            {
                throw new DotHttpAssertionException(
                    $"Expected Content-Type '{expectedContentType}' but no Content-Type header was present.");
            }

            if (!actualContentType.Equals(expectedContentType, StringComparison.OrdinalIgnoreCase))
            {
                throw new DotHttpAssertionException(
                    $"Expected Content-Type '{expectedContentType}' but got '{actualContentType}'.");
            }
        }

        /// <summary>
        /// Asserts that the response has the specified header and, optionally, the specified value.
        /// </summary>
        /// <param name="response">The HTTP response to check. Both response headers and content headers are searched.</param>
        /// <param name="headerName">The name of the header that must be present.</param>
        /// <param name="expectedValue">The value the header must have, compared without regard to case; or <see langword="null"/> to check only that the header is present. Multiple values are joined with <c>", "</c> before the comparison.</param>
        /// <exception cref="DotHttpAssertionException">
        /// The header is not present.
        /// -or-
        /// <paramref name="expectedValue"/> is not <see langword="null"/> and does not match the header value.
        /// </exception>
        /// <example>
        /// <code>
        /// DotHttpAssertions.AssertHeader(response, "X-Request-Id");
        /// DotHttpAssertions.AssertHeader(response, "Cache-Control", "no-store");
        /// </code>
        /// </example>
        public static void AssertHeader(HttpResponseMessage response, string headerName, string expectedValue = null)
        {
            string actualValue = null;

            if (response.Headers.TryGetValues(headerName, out var values))
            {
                actualValue = string.Join(", ", values);
            }
            else if (response.Content?.Headers is not null)
            {
                if (response.Content.Headers.TryGetValues(headerName, out var contentValues))
                {
                    actualValue = string.Join(", ", contentValues);
                }
            }

            if (actualValue is null)
            {
                throw new DotHttpAssertionException(
                    $"Expected header '{headerName}' but it was not present in the response.");
            }

            if (expectedValue is not null && !actualValue.Equals(expectedValue, StringComparison.OrdinalIgnoreCase))
            {
                throw new DotHttpAssertionException(
                    $"Expected header '{headerName}' to have value '{expectedValue}' but got '{actualValue}'.");
            }
        }

        /// <summary>
        /// Asynchronously asserts that the response body contains no common error pattern.
        /// </summary>
        /// <param name="response">The HTTP response to check.</param>
        /// <param name="maxBodyPreviewLength">The number of body characters to include in the failure message. The default is <see cref="DefaultMaxBodyPreviewLength"/>.</param>
        /// <returns>
        /// A task that represents the asynchronous assertion.
        /// </returns>
        /// <exception cref="DotHttpAssertionException">
        /// The body contains an error pattern, such as an <c>"error":</c> field or <c>"success":false</c>. This exception is stored into the returned task.
        /// </exception>
        /// <example>
        /// <code>
        /// await DotHttpAssertions.AssertNoErrorsInBodyAsync(response);
        /// </code>
        /// </example>
        public static async Task AssertNoErrorsInBodyAsync(HttpResponseMessage response, int maxBodyPreviewLength = DefaultMaxBodyPreviewLength)
        {
            // On .NET Framework 4.8, Content may be null
            var body = response.Content != null
                ? await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                : string.Empty;
            CheckForErrorPatterns(body, response.StatusCode, maxBodyPreviewLength);
        }

        /// <summary>
        /// Asynchronously asserts that the response status code matches the expected value.
        /// </summary>
        /// <param name="response">The HTTP response to check.</param>
        /// <param name="expectedStatusCode">The expected numeric status code, such as 201.</param>
        /// <param name="maxBodyPreviewLength">The number of body characters to include in the failure message. The default is <see cref="DefaultMaxBodyPreviewLength"/>.</param>
        /// <returns>
        /// A task that represents the asynchronous assertion.
        /// </returns>
        /// <exception cref="DotHttpAssertionException">
        /// The status code does not match <paramref name="expectedStatusCode"/>. This exception is stored into the returned task.
        /// </exception>
        /// <example>
        /// <code>
        /// await DotHttpAssertions.AssertStatusCodeAsync(response, 201); // Created
        /// await DotHttpAssertions.AssertStatusCodeAsync(response, 204); // No Content
        /// </code>
        /// </example>
        public static async Task AssertStatusCodeAsync(HttpResponseMessage response, int expectedStatusCode, int maxBodyPreviewLength = DefaultMaxBodyPreviewLength)
        {
            if ((int)response.StatusCode != expectedStatusCode)
            {
                var bodyPreview = await GetBodyPreviewAsync(response, maxBodyPreviewLength).ConfigureAwait(false);
                throw new DotHttpAssertionException(
                    $"Expected status code {expectedStatusCode} but got {(int)response.StatusCode} {response.StatusCode}. " +
                    $"Body preview: {bodyPreview}");
            }
        }

        /// <summary>
        /// Asynchronously asserts that the response meets common API contract expectations.
        /// </summary>
        /// <param name="response">The HTTP response to check.</param>
        /// <param name="checkStatusCode"><see langword="true"/> to require a success status code; otherwise, <see langword="false"/>. The default is <see langword="true"/>.</param>
        /// <param name="checkContentType"><see langword="true"/> to require a <c>Content-Type</c> header when the response has content; otherwise, <see langword="false"/>. The default is <see langword="true"/>.</param>
        /// <param name="checkBodyForErrors"><see langword="true"/> to scan the body of a successful response for error patterns; otherwise, <see langword="false"/>. The default is <see langword="true"/>.</param>
        /// <param name="logResponseOnFailure"><see langword="true"/> to include a body preview in failure messages; otherwise, <see langword="false"/>. The default is <see langword="true"/>.</param>
        /// <param name="maxBodyPreviewLength">The number of body characters to include in the failure message. The default is <see cref="DefaultMaxBodyPreviewLength"/>.</param>
        /// <returns>
        /// A task that represents the asynchronous assertion.
        /// </returns>
        /// <exception cref="DotHttpAssertionException">
        /// One of the enabled checks fails. This exception is stored into the returned task.
        /// </exception>
        /// <example>
        /// <code>
        /// var response = await httpClient.SendAsync(request);
        /// await DotHttpAssertions.AssertValidResponseAsync(response);
        /// </code>
        /// </example>
        public static async Task AssertValidResponseAsync(
            HttpResponseMessage response,
            bool checkStatusCode = true,
            bool checkContentType = true,
            bool checkBodyForErrors = true,
            bool logResponseOnFailure = true,
            int maxBodyPreviewLength = DefaultMaxBodyPreviewLength)
        {
            // 1. Status code check
            if (checkStatusCode && !response.IsSuccessStatusCode)
            {
                var message = $"Expected success status code but got {(int)response.StatusCode} {response.StatusCode}.";
                if (logResponseOnFailure)
                {
                    var bodyPreview = await GetBodyPreviewAsync(response, maxBodyPreviewLength).ConfigureAwait(false);
                    message += $" Body preview: {bodyPreview}";
                }

                throw new DotHttpAssertionException(message);
            }

            // 2. Content-Type validation
            if (checkContentType)
            {
                var contentLength = response.Content?.Headers?.ContentLength ?? 0;
                if (contentLength > 0 && response.Content?.Headers?.ContentType is null)
                {
                    throw new DotHttpAssertionException(
                        "Response has content but no Content-Type header was specified.");
                }
            }

            // 3. Check for error patterns in body
            if (checkBodyForErrors && response.IsSuccessStatusCode && response.Content != null)
            {
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                CheckForErrorPatterns(body, response.StatusCode, logResponseOnFailure ? maxBodyPreviewLength : 0);
            }
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Throws when the response body contains a common error pattern.
        /// </summary>
        /// <param name="body">The response body. A <see langword="null"/> or whitespace body passes.</param>
        /// <param name="statusCode">The HTTP status code, quoted in the failure message.</param>
        /// <param name="maxBodyPreviewLength">The number of body characters to include in the failure message, or 0 to leave the body out.</param>
        /// <exception cref="DotHttpAssertionException">
        /// <paramref name="body"/> contains an error pattern.
        /// </exception>
        /// <remarks>
        /// The patterns include JSON <c>"error":</c>, <c>"errors":</c>, <c>"fault":</c>, <c>"success":false</c>, and <c>"status":"error"</c>,
        /// and XML <c>&lt;error&gt;</c> elements. The search ignores case.
        /// </remarks>
        internal static void CheckForErrorPatterns(string body, System.Net.HttpStatusCode statusCode, int maxBodyPreviewLength)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return;
            }

            // Common API error patterns to detect
            var errorPatterns = new[]
            {
                ("\"error\":", "JSON error field detected"),
                ("\"errors\":", "JSON errors array detected"),
                ("\"success\":false", "Success flag is false"),
                ("\"success\": false", "Success flag is false"),
                ("\"status\":\"error\"", "Status field indicates error"),
                ("\"status\": \"error\"", "Status field indicates error"),
                ("<error>", "XML error element detected"),
                ("<Error>", "XML Error element detected"),
                ("\"fault\":", "JSON fault field detected"),
                ("\"Fault\":", "JSON Fault field detected"),
            };

            foreach (var (pattern, message) in errorPatterns)
            {
                if (body.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                {
                    var errorMessage = $"{message} in {(int)statusCode} {statusCode} response.";
                    if (maxBodyPreviewLength > 0)
                    {
                        errorMessage += $" Body preview: {Truncate(body, maxBodyPreviewLength)}";
                    }

                    throw new DotHttpAssertionException(errorMessage);
                }
            }
        }

        /// <summary>
        /// Asynchronously reads a preview of the response body for a failure message.
        /// </summary>
        /// <param name="response">The HTTP response to read.</param>
        /// <param name="maxLength">The maximum number of body characters in the preview.</param>
        /// <returns>
        /// A task object that, when awaited, produces the truncated body, <c>(empty)</c> when there is no body,
        /// or <c>(unable to read body)</c> when reading fails.
        /// </returns>
        internal static async Task<string> GetBodyPreviewAsync(HttpResponseMessage response, int maxLength)
        {
            // On .NET Framework 4.8, HttpResponseMessage.Content is null by default.
            // On modern .NET, it's initialized to EmptyContent.
            // Return "(empty)" for both cases for consistency.
            if (response.Content is null)
            {
                return "(empty)";
            }

            try
            {
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return Truncate(body, maxLength);
            }
            catch
            {
                return "(unable to read body)";
            }
        }

        /// <summary>
        /// Truncates a string to the specified length.
        /// </summary>
        /// <param name="value">The string to truncate.</param>
        /// <param name="maxLength">The maximum number of characters to keep.</param>
        /// <returns>
        /// <paramref name="value"/> unchanged when it fits; the first <paramref name="maxLength"/> characters followed by <c>...</c> when it does not;
        /// or <c>(empty)</c> when it is <see langword="null"/> or empty.
        /// </returns>
        internal static string Truncate(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "(empty)";
            }

            if (value.Length <= maxLength)
            {
                return value;
            }

            return value.Substring(0, maxLength) + "...";
        }

        #endregion

    }

}
