using System;
using System.Collections.Generic;

namespace CloudNimble.Breakdance.DotHttp.Models
{

    /// <summary>
    /// Represents a single HTTP request parsed from a .http file.
    /// </summary>
    /// <example>
    /// <code>
    /// # @name GetUsers
    /// GET {{baseUrl}}/users
    /// Accept: application/json
    /// Authorization: Bearer {{login.response.body.$.token}}
    /// </code>
    /// </example>
    /// <remarks>
    /// A request can use any standard HTTP method, chain to earlier responses through response references,
    /// load its body from a file, and override file-level variables.
    /// </remarks>
    public class DotHttpRequest
    {

        #region Properties

        /// <summary>
        /// Gets or sets the inline request body.
        /// </summary>
        /// <value>
        /// The body text, which may contain <c>{{variable}}</c> references resolved at run time; or <see langword="null"/>
        /// when the request has no inline body.
        /// </value>
        /// <remarks>
        /// When the body comes from a file, this property is <see langword="null"/> and <see cref="BodyFilePath"/> is set.
        /// </remarks>
        public string Body { get; set; }

        /// <summary>
        /// Gets or sets the path of the file that supplies the request body.
        /// </summary>
        /// <value>
        /// The path from the <c>&lt; path</c> body syntax, relative to the .http file; or <see langword="null"/> for an inline body.
        /// </value>
        /// <example>
        /// <code>
        /// POST {{baseUrl}}/upload
        /// Content-Type: application/octet-stream
        ///
        /// &lt; ./path/to/file.bin
        /// </code>
        /// </example>
        /// <remarks>
        /// The body is read from the file at run time.
        /// </remarks>
        public string BodyFilePath { get; set; }

        /// <summary>
        /// Gets or sets the comment lines that precede the request line.
        /// </summary>
        /// <value>
        /// The text of each <c>#</c> or <c>//</c> comment line, after its comment marker. The default is an empty list.
        /// </value>
        public List<string> Comments { get; set; } = [];

        /// <summary>
        /// Gets or sets the names of the requests whose responses this request references.
        /// </summary>
        /// <value>
        /// The request names, which must run before this request. The default is an empty list.
        /// </value>
        /// <example>
        /// <code>
        /// // A request using {{login.response.body.$.token}} would have "login" in DependsOn
        /// </code>
        /// </example>
        public List<string> DependsOn { get; set; } = [];

        /// <summary>
        /// Gets or sets a value that indicates whether the request references an earlier request's response.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the request contains a reference such as <c>{{login.response.body.$.token}}</c>;
        /// otherwise, <see langword="false"/>. The default is <see langword="false"/>.
        /// </value>
        public bool HasResponseReferences { get; set; }

        /// <summary>
        /// Gets or sets the request headers.
        /// </summary>
        /// <value>
        /// The header values, keyed by header name without regard to case as RFC 7230 requires. Values may contain
        /// <c>{{variable}}</c> references resolved at run time. The default is an empty dictionary.
        /// </value>
        public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets or sets the HTTP version named on the request line.
        /// </summary>
        /// <value>
        /// The version, such as <c>HTTP/1.1</c>, <c>HTTP/2</c>, or <c>HTTP/3</c>; or <see langword="null"/> to use the default version.
        /// </value>
        public string HttpVersion { get; set; }

        /// <summary>
        /// Gets a value that indicates whether the request body comes from a file.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if <see cref="BodyFilePath"/> is set; otherwise, <see langword="false"/>.
        /// </value>
        public bool IsFileBody => !string.IsNullOrEmpty(BodyFilePath);

        /// <summary>
        /// Gets or sets the line in the .http file where the request begins.
        /// </summary>
        /// <value>
        /// The one-based line number, used in diagnostics.
        /// </value>
        public int LineNumber { get; set; }

        /// <summary>
        /// Gets or sets the HTTP method.
        /// </summary>
        /// <value>
        /// The method, such as <c>GET</c>, <c>POST</c>, <c>PUT</c>, <c>PATCH</c>, <c>DELETE</c>, <c>HEAD</c>, <c>OPTIONS</c>,
        /// <c>TRACE</c>, or <c>CONNECT</c>.
        /// </value>
        public string Method { get; set; }

        /// <summary>
        /// Gets or sets the name of the request.
        /// </summary>
        /// <value>
        /// The name from a <c># @name RequestName</c> comment, or <see langword="null"/> when the request has none.
        /// </value>
        /// <remarks>
        /// The source generator derives the test method name from it, and other requests use it to reference this request's response.
        /// </remarks>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the text that follows the <c>###</c> separator on the same line.
        /// </summary>
        /// <value>
        /// The separator title, or <see langword="null"/> when the separator has none.
        /// </value>
        /// <example>
        /// <code>
        /// ### Get All Users
        /// GET {{baseUrl}}/users
        /// </code>
        /// </example>
        /// <remarks>
        /// When the request has no <c># @name</c>, the source generator derives the test method name from the separator title.
        /// </remarks>
        public string SeparatorTitle { get; set; }

        /// <summary>
        /// Gets or sets the request URL.
        /// </summary>
        /// <value>
        /// The URL, which may contain <c>{{variable}}</c> references resolved at run time.
        /// </value>
        public string Url { get; set; }

        /// <summary>
        /// Gets or sets the request-level variables that override file-level variables.
        /// </summary>
        /// <value>
        /// The variable values, keyed by variable name without regard to case. The default is an empty dictionary.
        /// </value>
        /// <example>
        /// <code>
        /// @baseUrl = https://override.example.com
        /// GET {{baseUrl}}/users
        /// </code>
        /// </example>
        /// <remarks>
        /// Variables defined after a request separator (###) but before the next request line
        /// apply only to that request and override file-level variables with the same name.
        /// </remarks>
        public Dictionary<string, string> Variables { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        #endregion

    }

}
