using System;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// One network request captured from the Starling session.
    /// </summary>
    /// <param name="Url">Request URL.</param>
    /// <param name="Method">HTTP method.</param>
    /// <param name="StatusCode">Response status, when the request completed.</param>
    /// <param name="Duration">Time to completion.</param>
    /// <param name="Error">Transport or CORS error, when the request failed.</param>
    public sealed record BrowserNetworkEntry(string Url, string Method, int? StatusCode, TimeSpan Duration, string? Error);

}
