using System;
using System.Net;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// Represents one network request captured from the Starling session. This class cannot be inherited.
    /// </summary>
    /// <param name="Url">The URL of the request.</param>
    /// <param name="Method">The HTTP method of the request.</param>
    /// <param name="StatusCode">The HTTP status code of the response, written to the JSON file as its number, or <see langword="null"/> if the request did not complete.</param>
    /// <param name="Duration">The time the request took to complete.</param>
    /// <param name="Error">The transport or CORS error, or <see langword="null"/> if the request did not fail.</param>
    public sealed record BrowserNetworkEntry(string Url, string Method, HttpStatusCode? StatusCode, TimeSpan Duration, string? Error);

}
