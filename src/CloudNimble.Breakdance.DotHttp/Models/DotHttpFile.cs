using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.DotHttp.Models
{

    /// <summary>
    /// Represents a parsed .http file, with its file-level variables and requests.
    /// </summary>
    /// <example>
    /// <code>
    /// @baseUrl = https://api.example.com
    ///
    /// ### Get all users
    /// GET {{baseUrl}}/users
    ///
    /// ### Create user
    /// POST {{baseUrl}}/users
    /// Content-Type: application/json
    ///
    /// {"name": "John"}
    /// </code>
    /// </example>
    /// <remarks>
    /// A .http file holds file-level variables and any number of requests separated by <c>###</c>.
    /// Variable names are case-sensitive, as the Microsoft .http file specification requires.
    /// </remarks>
    public class DotHttpFile
    {

        #region Properties

        /// <summary>
        /// Gets or sets the path of the .http file.
        /// </summary>
        /// <value>
        /// The path of the file, relative to the project.
        /// </value>
        public string FilePath { get; set; }

        /// <summary>
        /// Gets a value that indicates whether any request in the file depends on another request's response.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if any request uses a response reference such as <c>{{login.response.body.$.token}}</c>;
        /// otherwise, <see langword="false"/>.
        /// </value>
        public bool HasChainedRequests => Requests.Any(r => r.HasResponseReferences);

        /// <summary>
        /// Gets or sets the diagnostics reported while parsing the file.
        /// </summary>
        /// <value>
        /// The Roslyn diagnostics for content that could not be parsed. The default is an empty list.
        /// </value>
        public List<Diagnostic> Diagnostics { get; set; } = [];

        /// <summary>
        /// Gets or sets the HTTP requests defined in the file.
        /// </summary>
        /// <value>
        /// The requests, in the order they appear in the file. The default is an empty list.
        /// </value>
        /// <remarks>
        /// Requests are separated by <c>###</c> in the source file.
        /// </remarks>
        public List<DotHttpRequest> Requests { get; set; } = [];

        /// <summary>
        /// Gets or sets the file-level variables defined with <c>@name = value</c> syntax.
        /// </summary>
        /// <value>
        /// The variable values, keyed by case-sensitive variable name. The default is an empty dictionary.
        /// </value>
        /// <example>
        /// <code>
        /// @baseUrl = https://api.example.com
        /// @apiVersion = v2
        /// </code>
        /// </example>
        /// <remarks>
        /// Variable names are case-sensitive, as the Microsoft .http file specification requires.
        /// </remarks>
        public Dictionary<string, string> Variables { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        #endregion

    }

}
