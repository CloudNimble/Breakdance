using System;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// Represents one line of page console output captured from the Starling session. This class cannot be inherited.
    /// </summary>
    /// <param name="Timestamp">The time the line was recorded.</param>
    /// <param name="Level">The log level name, such as <c>Information</c>, <c>Warning</c>, or <c>Error</c>.</param>
    /// <param name="Message">The console text.</param>
    public sealed record BrowserConsoleEntry(DateTimeOffset Timestamp, string Level, string Message);

}
