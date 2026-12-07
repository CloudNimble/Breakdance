using System.Collections.Generic;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// Represents one node of the page's accessibility tree, without engine-specific element handles. This class cannot be inherited.
    /// </summary>
    public sealed class HeadlessAccessibilityNode
    {

        #region Properties

        /// <summary>
        /// Gets or initializes a value that indicates whether the node is a checked checkbox or radio button.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the node is checked; otherwise, <see langword="false"/>. The default is <see langword="false"/>.
        /// </value>
        public bool Checked { get; init; }

        /// <summary>
        /// Gets or initializes the child nodes.
        /// </summary>
        /// <value>
        /// The child nodes in document order. The default is an empty list.
        /// </value>
        public IReadOnlyList<HeadlessAccessibilityNode> Children { get; init; } = [];

        /// <summary>
        /// Gets or initializes a value that indicates whether the node has focus.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the node has focus; otherwise, <see langword="false"/>. The default is <see langword="false"/>.
        /// </value>
        public bool Focused { get; init; }

        /// <summary>
        /// Gets or initializes the heading level of the node.
        /// </summary>
        /// <value>
        /// A level from 1 to 6, or 0 if the node is not a heading.
        /// </value>
        public int HeadingLevel { get; init; }

        /// <summary>
        /// Gets or initializes the height of the node.
        /// </summary>
        /// <value>
        /// The height, in document CSS pixels.
        /// </value>
        public double Height { get; init; }

        /// <summary>
        /// Gets or initializes the accessible name of the node.
        /// </summary>
        /// <value>
        /// The accessible name. The default is an empty string.
        /// </value>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets or initializes the accessibility role of the node.
        /// </summary>
        /// <value>
        /// The role name. The default is an empty string.
        /// </value>
        public string Role { get; init; } = string.Empty;

        /// <summary>
        /// Gets or initializes the value a screen reader announces for a control.
        /// </summary>
        /// <value>
        /// The announced value, or <see langword="null"/> if the node has none.
        /// </value>
        public string? Value { get; init; }

        /// <summary>
        /// Gets or initializes the width of the node.
        /// </summary>
        /// <value>
        /// The width, in document CSS pixels.
        /// </value>
        public double Width { get; init; }

        /// <summary>
        /// Gets or initializes the left edge of the node.
        /// </summary>
        /// <value>
        /// The distance from the left of the document, in CSS pixels.
        /// </value>
        public double X { get; init; }

        /// <summary>
        /// Gets or initializes the top edge of the node.
        /// </summary>
        /// <value>
        /// The distance from the top of the document, in CSS pixels.
        /// </value>
        public double Y { get; init; }

        #endregion

    }

}
