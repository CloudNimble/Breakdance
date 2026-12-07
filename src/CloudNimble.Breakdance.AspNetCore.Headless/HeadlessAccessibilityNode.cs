using System.Collections.Generic;

namespace CloudNimble.Breakdance.AspNetCore.Headless
{

    /// <summary>
    /// One node of the page accessibility tree, without engine-specific element handles.
    /// </summary>
    public sealed class HeadlessAccessibilityNode
    {

        #region Properties

        /// <summary>
        /// Checked state for a checkbox or radio.
        /// </summary>
        public bool Checked { get; init; }

        /// <summary>
        /// Child nodes.
        /// </summary>
        public IReadOnlyList<HeadlessAccessibilityNode> Children { get; init; } = [];

        /// <summary>
        /// Whether this node is focused.
        /// </summary>
        public bool Focused { get; init; }

        /// <summary>
        /// Heading level 1–6, or 0.
        /// </summary>
        public int HeadingLevel { get; init; }

        /// <summary>
        /// Height of the node in document CSS pixels.
        /// </summary>
        public double Height { get; init; }

        /// <summary>
        /// Accessible name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Accessibility role name.
        /// </summary>
        public string Role { get; init; } = string.Empty;

        /// <summary>
        /// Value a screen reader would announce for a control.
        /// </summary>
        public string? Value { get; init; }

        /// <summary>
        /// Width of the node in document CSS pixels.
        /// </summary>
        public double Width { get; init; }

        /// <summary>
        /// Left edge in document CSS pixels.
        /// </summary>
        public double X { get; init; }

        /// <summary>
        /// Top edge in document CSS pixels.
        /// </summary>
        public double Y { get; init; }

        #endregion

    }

}
