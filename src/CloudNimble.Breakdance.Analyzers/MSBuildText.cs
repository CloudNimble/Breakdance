#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Edits MSBuild files as text, so every character a change does not touch is kept as it was. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A file is parsed only to find elements; each change is then made to the original text. Writing a parsed document back
    /// would change what XML treats as equivalent, such as <c>&lt;X/&gt;</c> becoming <c>&lt;X /&gt;</c> and single quotes
    /// becoming double.
    /// </para>
    /// <para>
    /// The BREAK7002 code fix and <c>dotnet breakdance upgrade</c> both use it: <c>Breakdance.Tools</c> compiles this file
    /// through a link, because the tool cannot reference the analyzer assembly. That is also why the class is internal.
    /// </para>
    /// </remarks>
    internal static class MSBuildText
    {

        #region Public Methods

        /// <summary>
        /// Cuts an element, and the whitespace before it, out of the text it was parsed from.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="element">The element, parsed from <paramref name="text"/> by <see cref="Parse"/>.</param>
        /// <returns>The text without the element.</returns>
        /// <remarks>
        /// The whitespace after the element stays, and it already separates the previous node from the next one the way the
        /// whitespace before the element did, so no blank line is added or lost.
        /// </remarks>
        public static string Cut(string text, XElement element)
        {
            var start = GetStart(text, element);
            var end = FindEnd(text, start);

            var cutFrom = start;
            while (cutFrom > 0 && char.IsWhiteSpace(text[cutFrom - 1]))
            {
                cutFrom--;
            }

            return text.Remove(cutFrom, end - cutFrom);
        }

        /// <summary>
        /// Parses an MSBuild file's text with the line information <see cref="Cut"/> and <see cref="SetAttributeValue"/> need.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The document.</returns>
        /// <exception cref="XmlException">
        /// <paramref name="text"/> is not well-formed XML.
        /// </exception>
        public static XDocument Parse(string text) => XDocument.Parse(text, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);

        /// <summary>
        /// Reads an MSBuild file.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="hasByteOrderMark">When this method returns, whether the file starts with a UTF-8 byte order mark.</param>
        /// <returns>The file's text, without the byte order mark.</returns>
        /// <exception cref="IOException">
        /// The file could not be read.
        /// </exception>
        public static string ReadFile(string path, out bool hasByteOrderMark)
        {
            // RS1035 bans file access in analyzers, which must not touch the disk while they run. No analyzer calls this
            // method: only the code fix, when the developer applies it, and dotnet breakdance upgrade do.
#pragma warning disable RS1035 // Do not use APIs banned for analyzers
            var bytes = File.ReadAllBytes(path);
#pragma warning restore RS1035 // Do not use APIs banned for analyzers
            var preamble = Encoding.UTF8.GetPreamble();
            hasByteOrderMark = bytes.Length >= preamble.Length && bytes.Take(preamble.Length).SequenceEqual(preamble);
            var offset = hasByteOrderMark ? preamble.Length : 0;
            return Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset);
        }

        /// <summary>
        /// Replaces the value of one of an element's attributes in the text it was parsed from.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="element">The element, parsed from <paramref name="text"/> by <see cref="Parse"/>.</param>
        /// <param name="attributeName">The attribute's name.</param>
        /// <param name="value">The new value. It must not need escaping in XML.</param>
        /// <returns>The text with the new value, and the attribute's quotes and spacing as they were.</returns>
        /// <exception cref="InvalidOperationException">
        /// The element's start tag has no attribute named <paramref name="attributeName"/>.
        /// </exception>
        public static string SetAttributeValue(string text, XElement element, string attributeName, string value)
        {
            var start = GetStart(text, element);
            var startTagEnd = FindStartTagEnd(text, start);
            var startTag = text.Substring(start, startTagEnd - start);

            var match = Regex.Match(startTag, $@"\s{Regex.Escape(attributeName)}\s*=\s*(?<quote>[""'])(?<value>.*?)\k<quote>", RegexOptions.Singleline);
            if (!match.Success)
            {
                throw new InvalidOperationException($"The <{element.Name.LocalName}> element has no {attributeName} attribute.");
            }

            var group = match.Groups["value"];
            return text.Remove(start + group.Index, group.Length).Insert(start + group.Index, value);
        }

        /// <summary>
        /// Sets the project's <c>LangVersion</c> to <paramref name="version"/>, or leaves the text alone when it already is.
        /// </summary>
        /// <param name="text">The file's text.</param>
        /// <param name="version">The language version, such as <c>14</c>. It must not need escaping in XML.</param>
        /// <param name="updated">When this method returns <see langword="true"/>, the changed text; otherwise, <paramref name="text"/>.</param>
        /// <returns>
        /// <see langword="true"/> if the text changed; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// An existing element keeps its tag and the text around it. A file with none gains one at the end of the first
        /// <c>PropertyGroup</c>'s start tag. A file with no <c>PropertyGroup</c> is left unchanged.
        /// </remarks>
        public static bool TrySetLangVersion(string text, string version, out string updated)
        {
            var element = Parse(text).Descendants().FirstOrDefault(candidate => candidate.Name.LocalName == "LangVersion");
            if (element is not null)
            {
                var start = GetStart(text, element);
                var startTagEnd = FindStartTagEnd(text, start);
                if (startTagEnd >= 2 && text[startTagEnd - 2] == '/')
                {
                    updated = text.Remove(start, startTagEnd - start).Insert(start, "<LangVersion>" + version + "</LangVersion>");
                    return true;
                }

                var end = FindEnd(text, start);
                var closing = text.LastIndexOf('<', end - 1);
                if (text.Substring(startTagEnd, closing - startTagEnd).Trim() == version)
                {
                    updated = text;
                    return false;
                }

                updated = text.Remove(startTagEnd, closing - startTagEnd).Insert(startTagEnd, version);
                return true;
            }

            var propertyGroup = Parse(text).Descendants().FirstOrDefault(candidate => candidate.Name.LocalName == "PropertyGroup");
            if (propertyGroup is null)
            {
                updated = text;
                return false;
            }

            var newline = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            var insertion = newline + "    <LangVersion>" + version + "</LangVersion>";
            updated = text.Insert(FindStartTagEnd(text, GetStart(text, propertyGroup)), insertion);
            return true;
        }

        /// <summary>
        /// Writes an MSBuild file.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="text">The text to write.</param>
        /// <param name="hasByteOrderMark">Whether to start the file with a UTF-8 byte order mark, as <see cref="ReadFile"/> reported.</param>
        /// <exception cref="IOException">
        /// The file could not be written.
        /// </exception>
        public static void WriteFile(string path, string text, bool hasByteOrderMark)
        {
            // RS1035: see ReadFile.
#pragma warning disable RS1035 // Do not use APIs banned for analyzers
            File.WriteAllText(path, text, new UTF8Encoding(hasByteOrderMark));
#pragma warning restore RS1035 // Do not use APIs banned for analyzers
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Finds where an element's text ends.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="start">The offset of the element's <c>&lt;</c>.</param>
        /// <returns>The offset just past the element's last <c>&gt;</c>.</returns>
        private static int FindEnd(string text, int start)
        {
            var startTagEnd = FindStartTagEnd(text, start);
            if (text[startTagEnd - 2] == '/')
            {
                return startTagEnd;
            }

            // The tag's qualified name is what follows '<', up to the first whitespace, '/' or '>'.
            var nameEnd = start + 1;
            while (nameEnd < text.Length && !char.IsWhiteSpace(text[nameEnd]) && text[nameEnd] is not '/' and not '>')
            {
                nameEnd++;
            }

            // The items and groups this class edits never contain an element of their own name, so the first closing tag of
            // that name after the start tag is the element's.
            var closingTag = "</" + text.Substring(start + 1, nameEnd - start - 1);
            var closing = text.IndexOf(closingTag, startTagEnd, StringComparison.Ordinal);
            return text.IndexOf('>', closing) + 1;
        }

        /// <summary>
        /// Finds where an element's start tag ends.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="start">The offset of the element's <c>&lt;</c>.</param>
        /// <returns>The offset just past the start tag's <c>&gt;</c>, the first one outside a quoted attribute value.</returns>
        private static int FindStartTagEnd(string text, int start)
        {
            var quote = '\0';
            for (var index = start + 1; index < text.Length; index++)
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
                    return index + 1;
                }
            }

            return text.Length;
        }

        /// <summary>
        /// Converts an element's line information to the offset of its <c>&lt;</c>.
        /// </summary>
        /// <param name="text">The text the element was parsed from.</param>
        /// <param name="element">The element, whose line information points at its name.</param>
        /// <returns>The offset of the element's <c>&lt;</c>.</returns>
        /// <remarks>
        /// XML counts <c>\r\n</c>, <c>\r</c> and <c>\n</c> each as one line ending, and columns from 1.
        /// </remarks>
        private static int GetStart(string text, XElement element)
        {
            var lineInfo = (IXmlLineInfo)element;
            var offset = 0;
            for (var line = 1; line < lineInfo.LineNumber; line++)
            {
                var next = text.IndexOfAny(['\r', '\n'], offset);
                offset = next + (text[next] == '\r' && next + 1 < text.Length && text[next + 1] == '\n' ? 2 : 1);
            }

            return offset + lineInfo.LinePosition - 2;
        }

        #endregion

    }

}
