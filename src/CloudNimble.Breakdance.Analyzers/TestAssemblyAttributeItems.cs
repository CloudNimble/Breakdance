#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text;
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
    /// the MSBuild namespace. An <c>ItemGroup</c> left with no items and no comments is removed with it.
    /// </para>
    /// <para>
    /// The file is parsed only to find the items; each one is then cut out of the original text with the whitespace before it.
    /// Writing the parsed document back would change what XML treats as equivalent, such as <c>&lt;X/&gt;</c> becoming
    /// <c>&lt;X /&gt;</c> and single quotes becoming double, so every other character of the file is kept as it was.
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
                updated = Cut(updated, element);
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
            // RS1035 bans file access in analyzers, which must not touch the disk while they run. No analyzer calls this
            // method: only the code fix, when the developer applies it, and dotnet breakdance upgrade do.
#pragma warning disable RS1035 // Do not use APIs banned for analyzers
            var bytes = File.ReadAllBytes(path);
            var preamble = Encoding.UTF8.GetPreamble();
            var hasByteOrderMark = bytes.Length >= preamble.Length && bytes.Take(preamble.Length).SequenceEqual(preamble);
            var offset = hasByteOrderMark ? preamble.Length : 0;
            var text = Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset);

            if (!TryRemove(text, out var updated))
            {
                return false;
            }

            File.WriteAllText(path, updated, new UTF8Encoding(hasByteOrderMark));
#pragma warning restore RS1035 // Do not use APIs banned for analyzers
            return true;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Cuts an element, and the whitespace before it, out of the text it was parsed from.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="element">The element, parsed from <paramref name="text"/> with line information.</param>
        /// <returns>The text without the element.</returns>
        /// <remarks>
        /// The whitespace after the element stays, and it already separates the previous node from the next one the way the
        /// whitespace before the element did, so no blank line is added or lost.
        /// </remarks>
        private static string Cut(string text, XElement element)
        {
            var start = GetOffset(text, (IXmlLineInfo)element) - 1;
            var end = FindEnd(text, start);

            var cutFrom = start;
            while (cutFrom > 0 && char.IsWhiteSpace(text[cutFrom - 1]))
            {
                cutFrom--;
            }

            return text.Remove(cutFrom, end - cutFrom);
        }

        /// <summary>
        /// Finds where an element's text ends.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="start">The offset of the element's <c>&lt;</c>.</param>
        /// <returns>The offset just past the element's last <c>&gt;</c>.</returns>
        private static int FindEnd(string text, int start)
        {
            // The start tag ends at the first '>' outside a quoted attribute value.
            var quote = '\0';
            var index = start + 1;
            for (; index < text.Length; index++)
            {
                var character = text[index];
                if (quote != '\0')
                {
                    quote = character == quote ? '\0' : quote;
                }
                else if (character is '"' or '\'')
                {
                    quote = character;
                }
                else if (character == '>')
                {
                    break;
                }
            }

            if (text[index - 1] == '/')
            {
                return index + 1;
            }

            // The tag's qualified name is what follows '<', up to the first whitespace, '/' or '>'.
            var nameEnd = start + 1;
            while (nameEnd < text.Length && !char.IsWhiteSpace(text[nameEnd]) && text[nameEnd] is not '/' and not '>')
            {
                nameEnd++;
            }

            // Neither an AssemblyAttribute item nor an ItemGroup can contain an element of its own name, so the first closing tag
            // of that name after the start tag is the element's.
            var closingTag = "</" + text.Substring(start + 1, nameEnd - start - 1);
            var closing = text.IndexOf(closingTag, index, StringComparison.Ordinal);
            return text.IndexOf('>', closing) + 1;
        }

        /// <summary>
        /// Finds the next element to remove: a matching item, or an <c>ItemGroup</c> a removal left empty.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The element, parsed with line information, or <see langword="null"/> when nothing is left to remove.</returns>
        private static XElement? FindNextRemoval(string text)
        {
            var document = XDocument.Parse(text, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
            var item = document.Descendants()
                .FirstOrDefault(element => element.Name.LocalName == AssemblyAttributeItemName
                    && element.Parent?.Name.LocalName == ItemGroupName
                    && ItemNameAttributes.Any(name => IsAttributeName(element.Attribute(name)?.Value)));

            // When the item is all its group holds, besides whitespace, the group goes with it.
            var group = item?.Parent;
            return group is not null && group.Nodes().All(node => node == item || node is XText { Value: var value } && string.IsNullOrWhiteSpace(value))
                ? group
                : item;
        }

        /// <summary>
        /// Converts an element's line information to an offset in the text.
        /// </summary>
        /// <param name="text">The text the element was parsed from.</param>
        /// <param name="lineInfo">The element's line information, which points at its name.</param>
        /// <returns>The offset of the element's name.</returns>
        /// <remarks>
        /// XML counts <c>\r\n</c>, <c>\r</c> and <c>\n</c> each as one line ending, and columns from 1.
        /// </remarks>
        private static int GetOffset(string text, IXmlLineInfo lineInfo)
        {
            var offset = 0;
            for (var line = 1; line < lineInfo.LineNumber; line++)
            {
                var next = text.IndexOfAny(['\r', '\n'], offset);
                offset = next + (text[next] == '\r' && next + 1 < text.Length && text[next + 1] == '\n' ? 2 : 1);
            }

            return offset + lineInfo.LinePosition - 1;
        }

        #endregion

    }

}
