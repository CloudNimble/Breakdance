using System;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// One page-console line captured from the Starling session.
    /// </summary>
    /// <param name="Timestamp">When the line was recorded.</param>
    /// <param name="Level">Log level name (Information, Warning, Error, …).</param>
    /// <param name="Message">Console text.</param>
    public sealed record BrowserConsoleEntry(DateTimeOffset Timestamp, string Level, string Message);

}
