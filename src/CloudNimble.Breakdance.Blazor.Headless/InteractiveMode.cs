namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Which Blazor interactive runtime the headless host should arm.
    /// </summary>
    public enum InteractiveMode
    {
        /// <summary>
        /// SignalR circuit. Events leave the browser.
        /// </summary>
        Server = 0,

        /// <summary>
        /// .NET WASM in the page. Events stay in the browser.
        /// </summary>
        WebAssembly = 1,

        /// <summary>
        /// Server while WASM is uncached, WASM on later visits once the bundle is cached.
        /// Does not switch while a component instance is on the page.
        /// </summary>
        Auto = 2
    }

}
