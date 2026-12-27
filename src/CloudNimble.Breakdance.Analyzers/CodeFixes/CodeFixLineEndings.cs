using System;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Reads the line ending a document already uses, so a code fix does not rewrite an LF file with CRLF.
    /// </summary>
    internal static class CodeFixLineEndings
    {

        #region Internal Methods

        /// <summary>
        /// Returns the syntax reformatted with the line ending <paramref name="document"/> already uses.
        /// </summary>
        /// <param name="node">The syntax to reformat.</param>
        /// <param name="document">The file being edited, which supplies the line ending.</param>
        /// <returns>The reformatted syntax.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> or <paramref name="document"/> is <see langword="null"/>.</exception>
        internal static TNode Normalize<TNode>(TNode node, SyntaxNode document)
            where TNode : SyntaxNode
        {
            if (node is null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            if (document is null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            return node.NormalizeWhitespace(eol: Text(document));
        }

        /// <summary>
        /// Returns the line-ending text <paramref name="node"/> already uses.
        /// </summary>
        /// <param name="node">The syntax whose file is being edited.</param>
        /// <returns>
        /// The first line ending in <paramref name="node"/>, or a line feed when the file has none.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
        internal static string Text(SyntaxNode node)
        {
            if (node is null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            var text = node.ToFullString();
            var carriageReturn = text.IndexOf('\r');
            var lineFeed = text.IndexOf('\n');
            if (carriageReturn >= 0 && lineFeed == carriageReturn + 1)
            {
                return "\r\n";
            }

            if (lineFeed >= 0)
            {
                return "\n";
            }

            return carriageReturn >= 0 ? "\r" : "\n";
        }

        /// <summary>
        /// Returns one end-of-line trivia matching <paramref name="node"/>.
        /// </summary>
        /// <param name="node">The syntax whose file is being edited.</param>
        /// <returns>A trivia list containing that line ending.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
        internal static SyntaxTriviaList Trivia(SyntaxNode node) =>
            SyntaxFactory.TriviaList(SyntaxFactory.EndOfLine(Text(node)));

        #endregion

    }

}
