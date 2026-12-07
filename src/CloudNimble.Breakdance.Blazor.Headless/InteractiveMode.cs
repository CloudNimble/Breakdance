namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Specifies the Blazor interactive runtime that the headless host enables.
    /// </summary>
    public enum InteractiveMode
    {
        /// <summary>
        /// Interactive Server, where a SignalR circuit carries events from the browser to the server.
        /// </summary>
        Server = 0,

        /// <summary>
        /// Interactive WebAssembly, where the .NET runtime runs in the page and events stay in the browser.
        /// </summary>
        WebAssembly = 1,

        /// <summary>
        /// Interactive Auto, which uses Server until the WebAssembly bundle is cached and WebAssembly on later visits.
        /// A component already on the page does not switch runtimes.
        /// </summary>
        Auto = 2
    }

}
