#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Removes the <c>&lt;AssemblyAttribute&gt;</c> items that add the obsolete <c>[BreakdanceTestAssembly]</c> from an MSBuild
    /// file. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The BREAK7002 code fix and <c>dotnet breakdance upgrade</c> both use it: <c>Breakdance.Tools</c> compiles this file
    /// through a link, because the tool cannot reference the analyzer assembly. That is also why the class is internal and
    /// writes its names out instead of composing them from <c>BreakdanceNames</c>, which the tool does not compile.
    /// </para>
    /// <para>
    /// An item matches when its <c>Include</c> or <c>Update</c> is the attribute's name, with or without the <c>Attribute</c>
    /// suffix and a <c>global::</c> prefix, whatever elements it contains, in an SDK-style project or a legacy one that declares
    /// the MSBuild namespace. An <c>ItemGroup</c> left with no items and no comments is removed with it. Each item is cut out
    /// of the original text by <see cref="MSBuildText"/>, so every other character of the file is kept as it was.
    /// </para>
    /// </remarks>
    internal static class TestAssemblyAttributeItems
    {

        #region Fields

        /// <summary>
        /// The full name of the obsolete attribute.
        /// </summary>
        internal const string AttributeTypeName = AttributeShortTypeName + AttributeSuffix;

        /// <summary>
        /// The name of the MSBuild item that adds an assembly attribute.
        /// </summary>
        private const string AssemblyAttributeItemName = "AssemblyAttribute";

        /// <summary>
        /// The full name of the obsolete attribute without its <c>Attribute</c> suffix, as earlier releases told you to write it.
        /// </summary>
        private const string AttributeShortTypeName = "CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly";

        /// <summary>
        /// The suffix C# lets an attribute's name leave out.
        /// </summary>
        private const string AttributeSuffix = "Attribute";

        /// <summary>
        /// The prefix that qualifies a name from the global namespace.
        /// </summary>
        private const string GlobalPrefix = "global::";

        /// <summary>
        /// The names of the item attributes that name the assembly attribute.
        /// </summary>
        private static readonly string[] ItemNameAttributes = ["Include", "Update"];

        /// <summary>
        /// The name of the MSBuild element that groups items.
        /// </summary>
        private const string ItemGroupName = "ItemGroup";

        #endregion

        #region Public Methods

        /// <summary>
        /// Determines whether an item names the obsolete attribute.
        /// </summary>
        /// <param name="value">The value of the item's <c>Include</c> or <c>Update</c>.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="value"/> is the attribute's name, with or without its suffix; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool IsAttributeName(string? value)
        {
            if (value is null)
            {
                return false;
            }

            var name = value.Trim();
            if (name.StartsWith(GlobalPrefix, StringComparison.Ordinal))
            {
                name = name.Substring(GlobalPrefix.Length);
            }

            return name == AttributeShortTypeName || name == AttributeTypeName;
        }

        /// <summary>
        /// Removes the items from an MSBuild file's text.
        /// </summary>
        /// <param name="text">The file's text.</param>
        /// <param name="updated">When this method returns <see langword="true"/>, the text without the items; otherwise, <paramref name="text"/>.</param>
        /// <returns>
        /// <see langword="true"/> if the text had at least one item; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="XmlException">
        /// <paramref name="text"/> is not well-formed XML.
        /// </exception>
        public static bool TryRemove(string text, out string updated)
        {
            updated = text;

            // One element is cut out per pass, and the text parsed again, so every position comes from the current text.
            while (FindNextRemoval(updated) is { } element)
            {
                updated = MSBuildText.Cut(updated, element);
            }

            return !ReferenceEquals(updated, text);
        }

        /// <summary>
        /// Removes the items from an MSBuild file on disk.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        /// <returns>
        /// <see langword="true"/> if the file had at least one item and was rewritten; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="IOException">
        /// The file could not be read or written.
        /// </exception>
        /// <exception cref="XmlException">
        /// The file is not well-formed XML.
        /// </exception>
        /// <remarks>
        /// The file keeps its encoding: a UTF-8 byte order mark is written back only when the file had one.
        /// </remarks>
        public static bool TryRemoveFromFile(string path)
        {
            var text = MSBuildText.ReadFile(path, out var hasByteOrderMark);
            if (!TryRemove(text, out var updated))
            {
                return false;
            }

            MSBuildText.WriteFile(path, updated, hasByteOrderMark);
            return true;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Finds the next element to remove: a matching item, or an <c>ItemGroup</c> the item is the only content of.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The element, parsed with line information, or <see langword="null"/> when nothing is left to remove.</returns>
        private static XElement? FindNextRemoval(string text)
        {
            var item = MSBuildText.Parse(text).Descendants()
                .FirstOrDefault(element => element.Name.LocalName == AssemblyAttributeItemName
                    && element.Parent?.Name.LocalName == ItemGroupName
                    && ItemNameAttributes.Any(name => IsAttributeName(element.Attribute(name)?.Value)));

            // When the item is all its group holds, besides whitespace, the group goes with it.
            var group = item?.Parent;
            return group is not null && group.Nodes().All(node => node == item || node is XText { Value: var value } && string.IsNullOrWhiteSpace(value))
                ? group
                : item;
        }

        #endregion

    }

}
