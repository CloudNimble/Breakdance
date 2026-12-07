namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Specifies the states of the .http file parser's state machine.
    /// </summary>
    internal enum ParserState
    {

        /// <summary>
        /// The initial state, in which the parser looks for variables, comments, or request lines.
        /// </summary>
        Start,

        /// <summary>
        /// The header state, in which the parser reads request headers until it reaches an empty line.
        /// </summary>
        InHeaders,

        /// <summary>
        /// The body state, in which the parser reads the request body until the end of the file or the next request separator.
        /// </summary>
        InBody

    }

}
