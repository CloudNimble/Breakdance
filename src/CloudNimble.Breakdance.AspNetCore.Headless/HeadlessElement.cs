namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// Represents a snapshot of a DOM node returned from a page query. This class cannot be inherited.
    /// </summary>
    public sealed class HeadlessElement
    {

        #region Properties

        /// <summary>
        /// Gets or initializes the inner HTML of the node.
        /// </summary>
        /// <value>
        /// The inner HTML. The default is an empty string.
        /// </value>
        public string Html { get; init; } = string.Empty;

        /// <summary>
        /// Gets or initializes the <c>id</c> attribute of the element.
        /// </summary>
        /// <value>
        /// The element's id, or an empty string if it has none.
        /// </value>
        public string Id { get; init; } = string.Empty;

        /// <summary>
        /// Gets or initializes the tag name of the element.
        /// </summary>
        /// <value>
        /// The tag name. The default is an empty string.
        /// </value>
        public string TagName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or initializes the text content of the node.
        /// </summary>
        /// <value>
        /// The text content. The default is an empty string.
        /// </value>
        public string Text { get; init; } = string.Empty;

        /// <summary>
        /// Gets or initializes the current value of the node when it is a form control.
        /// </summary>
        /// <value>
        /// The control's value, or <see langword="null"/> if the node is not a form control.
        /// </value>
        public string? Value { get; init; }

        #endregion

    }

}
