namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// A snapshot of a DOM node returned from a page query.
    /// </summary>
    public sealed class HeadlessElement
    {

        #region Properties

        /// <summary>
        /// Inner HTML of the node.
        /// </summary>
        public string Html { get; init; } = string.Empty;

        /// <summary>
        /// Element id, if any.
        /// </summary>
        public string Id { get; init; } = string.Empty;

        /// <summary>
        /// Tag name.
        /// </summary>
        public string TagName { get; init; } = string.Empty;

        /// <summary>
        /// Text content.
        /// </summary>
        public string Text { get; init; } = string.Empty;

        /// <summary>
        /// Form-control value, when the node is an input.
        /// </summary>
        public string? Value { get; init; }

        #endregion

    }

}
