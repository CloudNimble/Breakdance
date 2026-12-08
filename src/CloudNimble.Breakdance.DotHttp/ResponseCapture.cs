using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Stores the responses of named requests and resolves the references that chained requests make to them.
    /// This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// var capture = new ResponseCapture();
    /// await capture.CaptureAsync("login", loginResponse);
    ///
    /// // Later, resolve a reference from the captured response
    /// var token = capture.ResolveReference("{{login.response.body.$.token}}");
    /// var header = capture.ResolveReference("{{login.response.headers.X-Request-Id}}");
    /// </code>
    /// </example>
    /// <remarks>
    /// A reference takes one of these forms: <c>{{name.response.body.$.path}}</c> for a JSONPath query,
    /// <c>{{name.response.body./xpath}}</c> for an XPath query, <c>{{name.response.body.*}}</c> for the whole body,
    /// <c>{{name.response.headers.HeaderName}}</c> for a header, and <c>{{name.request.body...}}</c> for the request body.
    /// Request names are matched without regard to case.
    /// </remarks>
    public sealed partial class ResponseCapture
    {

        #region Fields

        private readonly Dictionary<string, CapturedResponse> _responses = new Dictionary<string, CapturedResponse>(StringComparer.OrdinalIgnoreCase);

        #endregion

        #region Public Methods

        /// <summary>
        /// Asynchronously stores a response so that later requests can reference it.
        /// </summary>
        /// <param name="name">The request name from its <c># @name</c> directive. A <see langword="null"/> or empty name stores nothing.</param>
        /// <param name="response">The HTTP response to store. Its body is read, and its response and content headers are copied.</param>
        /// <param name="requestBody">The body of the request that produced the response, for <c>{{name.request.body...}}</c> references; or <see langword="null"/>.</param>
        /// <returns>
        /// A task that represents the asynchronous capture.
        /// </returns>
        /// <example>
        /// <code>
        /// var capture = new ResponseCapture();
        /// var response = await httpClient.SendAsync(request);
        /// await capture.CaptureAsync("createUser", response, requestBodyJson);
        /// </code>
        /// </example>
        /// <remarks>
        /// A second capture under the same name replaces the first.
        /// </remarks>
        public async Task CaptureAsync(string name, HttpResponseMessage response, string requestBody = null)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            var body = response.Content != null
                ? await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                : string.Empty;

            var captured = new CapturedResponse
            {
                ResponseBody = body,
                RequestBody = requestBody,
                StatusCode = (int)response.StatusCode
            };

            // Capture headers
            foreach (var header in response.Headers)
            {
                captured.ResponseHeaders[header.Key] = string.Join(", ", header.Value);
            }

            if (response.Content?.Headers != null)
            {
                foreach (var header in response.Content.Headers)
                {
                    captured.ResponseHeaders[header.Key] = string.Join(", ", header.Value);
                }
            }

            _responses[name] = captured;
        }

        /// <summary>
        /// Removes every stored response.
        /// </summary>
        /// <example>
        /// <code>
        /// var capture = new ResponseCapture();
        /// // ... capture some responses ...
        /// capture.Clear(); // Reset for new test
        /// </code>
        /// </example>
        public void Clear()
        {
            _responses.Clear();
        }

        /// <summary>
        /// Gets the stored response body of a named request.
        /// </summary>
        /// <param name="name">The request name, matched without regard to case.</param>
        /// <returns>
        /// The response body, or <see langword="null"/> when no response is stored under <paramref name="name"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// var capture = new ResponseCapture();
        /// await capture.CaptureAsync("login", response);
        /// var body = capture.GetResponseBody("login");
        /// </code>
        /// </example>
        public string GetResponseBody(string name)
        {
            return _responses.TryGetValue(name, out var captured) ? captured.ResponseBody : null;
        }

        /// <summary>
        /// Determines whether a response is stored for the specified request.
        /// </summary>
        /// <param name="name">The request name, matched without regard to case.</param>
        /// <returns>
        /// <see langword="true"/> if a response is stored under <paramref name="name"/>; otherwise, <see langword="false"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// if (capture.HasResponse("login"))
        /// {
        ///     var token = capture.ResolveReference("{{login.response.body.$.token}}");
        /// }
        /// </code>
        /// </example>
        public bool HasResponse(string name)
        {
            return _responses.ContainsKey(name);
        }

        /// <summary>
        /// Replaces every response reference in a string with its value.
        /// </summary>
        /// <param name="input">The text, which may contain response references.</param>
        /// <returns>
        /// The text with its references resolved, or <paramref name="input"/> unchanged when it is <see langword="null"/> or empty.
        /// A reference to a request that has no stored response is left as written.
        /// </returns>
        /// <example>
        /// <code>
        /// var url = "https://api.example.com/users/{{login.response.body.$.userId}}";
        /// var resolvedUrl = capture.ResolveAllReferences(url);
        /// </code>
        /// </example>
        public string ResolveAllReferences(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            return ResponseReferenceRegex().Replace(input, match => ResolveReference(match.Value));
        }

        /// <summary>
        /// Resolves one response reference to its value.
        /// </summary>
        /// <param name="reference">The whole reference, braces included, such as <c>{{login.response.body.$.token}}</c>.</param>
        /// <returns>
        /// The referenced value; an empty string when a body query finds nothing; or <paramref name="reference"/> unchanged
        /// when it is not a reference, its request has no stored response, or its header is missing.
        /// </returns>
        /// <example>
        /// <code>
        /// var capture = new ResponseCapture();
        /// await capture.CaptureAsync("login", response);
        /// var token = capture.ResolveReference("{{login.response.body.$.token}}");
        /// </code>
        /// </example>
        public string ResolveReference(string reference)
        {
            var match = ResponseReferenceRegex().Match(reference);
            if (!match.Success)
            {
                return reference;
            }

            var requestName = match.Groups[1].Value;
            var sourceType = match.Groups[2].Value.ToLowerInvariant(); // response or request
            var partType = match.Groups[3].Value.ToLowerInvariant();   // body or headers
            var path = match.Groups[4].Value;

            if (!_responses.TryGetValue(requestName, out var captured))
            {
                return reference; // Request not captured yet
            }

            if (partType == "headers")
            {
                if (captured.ResponseHeaders.TryGetValue(path, out var headerValue))
                {
                    return headerValue;
                }
                return reference;
            }

            if (partType == "body")
            {
                var body = sourceType == "request" ? captured.RequestBody : captured.ResponseBody;

                if (path == "*")
                {
                    return body ?? string.Empty;
                }

                if (path.StartsWith("$."))
                {
                    return EvaluateJsonPath(body, path);
                }

                if (path.StartsWith("/"))
                {
                    return EvaluateXPath(body, path);
                }

                // Fallback: try as simple JSON property path
                return EvaluateSimpleJsonPath(body, path);
            }

            return reference;
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Evaluates a JSONPath expression against a JSON document.
        /// </summary>
        /// <param name="json">The JSON text to query.</param>
        /// <param name="path">The JSONPath expression, which starts with <c>$.</c>, such as <c>$.user.name</c>.</param>
        /// <returns>
        /// The value found, or an empty string when the path matches nothing or <paramref name="json"/> is empty or malformed.
        /// </returns>
        /// <remarks>
        /// Only property access and single array indexers, such as <c>$.items[0].id</c>, are supported.
        /// </remarks>
        internal string EvaluateJsonPath(string json, string path)
        {
            if (string.IsNullOrEmpty(json))
            {
                return string.Empty;
            }

            try
            {
                using var document = JsonDocument.Parse(json);
                var element = document.RootElement;

                // Simple JSONPath evaluation (supports basic paths like $.user.name or $.items[0].id)
                var pathParts = path.Substring(2).Split('.');

                foreach (var part in pathParts)
                {
                    if (string.IsNullOrEmpty(part))
                    {
                        continue;
                    }

                    // Check for array indexer
                    var arrayMatch = Regex.Match(part, @"^(\w+)\[(\d+)\]$");
                    if (arrayMatch.Success)
                    {
                        var propertyName = arrayMatch.Groups[1].Value;
                        var index = int.Parse(arrayMatch.Groups[2].Value);

                        if (element.TryGetProperty(propertyName, out var arrayElement) &&
                            arrayElement.ValueKind == JsonValueKind.Array &&
                            index < arrayElement.GetArrayLength())
                        {
                            element = arrayElement[index];
                        }
                        else
                        {
                            return string.Empty;
                        }
                    }
                    else if (element.TryGetProperty(part, out var property))
                    {
                        element = property;
                    }
                    else
                    {
                        return string.Empty;
                    }
                }

                return GetJsonElementValue(element);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Evaluates a property path that lacks the <c>$.</c> prefix against a JSON document.
        /// </summary>
        /// <param name="json">The JSON text to query.</param>
        /// <param name="propertyPath">The property path, such as <c>user.name</c>.</param>
        /// <returns>
        /// The value found, or an empty string when the path matches nothing.
        /// </returns>
        internal string EvaluateSimpleJsonPath(string json, string propertyPath)
        {
            // Handle simple property paths without $. prefix
            return EvaluateJsonPath(json, "$." + propertyPath);
        }

        /// <summary>
        /// Evaluates an XPath expression against an XML document.
        /// </summary>
        /// <param name="xml">The XML text to query.</param>
        /// <param name="path">The XPath expression.</param>
        /// <returns>
        /// The inner text of the first matching node, or an empty string when nothing matches or <paramref name="xml"/> is empty or malformed.
        /// </returns>
        internal string EvaluateXPath(string xml, string path)
        {
            if (string.IsNullOrEmpty(xml))
            {
                return string.Empty;
            }

            try
            {
                var doc = new System.Xml.XmlDocument();
                doc.LoadXml(xml);
                var node = doc.SelectSingleNode(path);
                return node?.InnerText ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Converts a JSON element to the string that substitution uses.
        /// </summary>
        /// <param name="element">The JSON element to convert.</param>
        /// <returns>
        /// The string value of a string; <c>true</c> or <c>false</c> for a Boolean; an empty string for <c>null</c>;
        /// or the raw JSON text for a number, object, or array.
        /// </returns>
        internal string GetJsonElementValue(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    return element.GetString();
                case JsonValueKind.Number:
                    return element.GetRawText();
                case JsonValueKind.True:
                    return "true";
                case JsonValueKind.False:
                    return "false";
                case JsonValueKind.Null:
                    return string.Empty;
                default:
                    return element.GetRawText();
            }
        }

        #endregion

        #region Regex Patterns

        // Pattern constants - single source of truth for both GeneratedRegex and compiled Regex
        private const string ResponseReferencePattern = @"\{\{(\w+)\.(response|request)\.(body|headers)\.([^}]+)\}\}";

#if NET10_0_OR_GREATER
        /// <summary>
        /// Gets the regular expression that matches response references, such as <c>{{name.response.body.$.path}}</c>
        /// or <c>{{name.response.headers.HeaderName}}</c>.
        /// </summary>
        /// <returns>
        /// The source-generated regular expression.
        /// </returns>
        [GeneratedRegex(ResponseReferencePattern, RegexOptions.CultureInvariant)]
        private static partial Regex ResponseReferenceRegex();
#else
        private static readonly Regex _responseReferenceRegex = new Regex(
            ResponseReferencePattern,
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static Regex ResponseReferenceRegex() => _responseReferenceRegex;
#endif

        #endregion

    }

}
