using System;
using System.Collections.Generic;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Represents a captured HTTP response with its body, headers, and related metadata.
    /// </summary>
    internal class CapturedResponse
    {

        #region Properties

        /// <summary>
        /// Gets or sets the body of the request that produced the response.
        /// </summary>
        /// <value>
        /// The request body, or <see langword="null"/> when the request had none.
        /// </value>
        public string RequestBody { get; set; }

        /// <summary>
        /// Gets or sets the response body.
        /// </summary>
        /// <value>
        /// The response body as text.
        /// </value>
        public string ResponseBody { get; set; }

        /// <summary>
        /// Gets the response headers.
        /// </summary>
        /// <value>
        /// The response headers, keyed by header name without regard to case.
        /// </value>
        public Dictionary<string, string> ResponseHeaders { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets or sets the HTTP status code of the response.
        /// </summary>
        /// <value>
        /// The numeric HTTP status code, such as 200.
        /// </value>
        public int StatusCode { get; set; }

        #endregion

    }

}
