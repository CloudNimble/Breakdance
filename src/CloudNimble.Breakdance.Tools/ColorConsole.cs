using System;
using System.Text.RegularExpressions;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Provides methods that write colored text to the console. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// Each method restores the previous foreground color after it writes.
    /// </remarks>
    public static partial class ColorConsole
    {

        /// <summary>
        /// Writes a line of text in the specified color.
        /// </summary>
        /// <param name="text">The text to write. A <see langword="null"/> or empty text writes an empty line.</param>
        /// <param name="color">The foreground color, or <see langword="null"/> to use the current color.</param>
        public static void WriteLine(string text, ConsoleColor? color = null)
        {
            if (string.IsNullOrEmpty(text))
            {
                Console.WriteLine();
                return;
            }

            if (color.HasValue)
            {
                var oldColor = Console.ForegroundColor;
                Console.ForegroundColor = color.Value;
                Console.WriteLine(text);
                Console.ForegroundColor = oldColor;
            }
            else
            {
                Console.WriteLine(text);
            }
        }

        /// <summary>
        /// Writes a line of text in the color with the specified name.
        /// </summary>
        /// <param name="text">The text to write. A <see langword="null"/> or empty text writes an empty line.</param>
        /// <param name="color">The name of a <see cref="ConsoleColor"/> value, compared without regard to case. An empty or unknown name uses the current color.</param>
        public static void WriteLine(string text, string color)
        {
            if (string.IsNullOrEmpty(text))
            {
                WriteLine(text);
                return;
            }

            if (string.IsNullOrEmpty(color))
            {
                WriteLine(text);
                return;
            }

            if (Enum.TryParse(color, true, out ConsoleColor col))
            {
                WriteLine(text, col);
            }
            else
            {
                WriteLine(text);
            }
        }

        /// <summary>
        /// Writes text, without a line break, in the specified color.
        /// </summary>
        /// <param name="text">The text to write. A <see langword="null"/> or empty text writes nothing.</param>
        /// <param name="color">The foreground color, or <see langword="null"/> to use the current color.</param>
        public static void Write(string text, ConsoleColor? color = null)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (color.HasValue)
            {
                var oldColor = Console.ForegroundColor;
                Console.ForegroundColor = color.Value;
                Console.Write(text);
                Console.ForegroundColor = oldColor;
            }
            else
            {
                Console.Write(text);
            }
        }

        /// <summary>
        /// Writes text, without a line break, in the color with the specified name.
        /// </summary>
        /// <param name="text">The text to write. A <see langword="null"/> or empty text writes nothing.</param>
        /// <param name="color">The name of a <see cref="ConsoleColor"/> value, compared without regard to case. An empty or unknown name uses the current color.</param>
        public static void Write(string text, string color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (string.IsNullOrEmpty(color))
            {
                Write(text);
                return;
            }

            if (Enum.TryParse(color, true, out ConsoleColor col))
            {
                Write(text, col);
            }
            else
            {
                Write(text);
            }
        }

        #region Wrappers and Templates

        /// <summary>
        /// Writes a header line between two rules of the same length.
        /// </summary>
        /// <param name="headerText">The header text. A <see langword="null"/> or empty text writes nothing.</param>
        /// <param name="wrapperChar">The character the rules are made of. The default is <c>-</c>.</param>
        /// <param name="headerColor">The color of the header text. The default is <see cref="ConsoleColor.Yellow"/>.</param>
        /// <param name="dashColor">The color of the rules. The default is <see cref="ConsoleColor.DarkGray"/>.</param>
        /// <example>
        /// <code>
        /// ColorConsole.WriteWrappedHeader("Header Text");
        /// // -----------
        /// // Header Text
        /// // -----------
        /// </code>
        /// </example>
        public static void WriteWrappedHeader(string headerText,
                                                char wrapperChar = '-',
                                                ConsoleColor headerColor = ConsoleColor.Yellow,
                                                ConsoleColor dashColor = ConsoleColor.DarkGray)
        {
            if (string.IsNullOrEmpty(headerText)) return;

            string line = new(wrapperChar, headerText.Length);

            WriteLine(line, dashColor);
            WriteLine(headerText, headerColor);
            WriteLine(line, dashColor);
        }

        /// <summary>
        /// Writes a line of text in which <c>[color]...[/color]</c> blocks are written in the named color.
        /// </summary>
        /// <param name="text">The text to write. A <see langword="null"/> or empty text writes an empty line.</param>
        /// <param name="baseTextColor">The color of the text outside the blocks, or <see langword="null"/> to use the current color.</param>
        /// <example>
        /// <code>
        /// ColorConsole.WriteEmbeddedColorLine("This is [red]red[/red] text and this is [cyan]cyan[/cyan] text.");
        /// </code>
        /// </example>
        /// <remarks>
        /// Color names are <see cref="ConsoleColor"/> names, compared without regard to case. A block with an unknown name is written in the current color.
        /// </remarks>
        public static void WriteEmbeddedColorLine(string text, ConsoleColor? baseTextColor = null)
        {
            baseTextColor ??= Console.ForegroundColor;

            if (string.IsNullOrEmpty(text))
            {
                WriteLine(string.Empty);
                return;
            }

            var at = text.IndexOf('[');
            var at2 = text.IndexOf(']');
            if (at == -1 || at2 <= at)
            {
                WriteLine(text, baseTextColor);
                return;
            }

            while (true)
            {
                var match = ColorBlockRegEx().Match(text);
                if (match.Length < 1)
                {
                    Write(text, baseTextColor);
                    break;
                }

                // write up to expression
                Write(text.AsSpan(0, match.Index).ToString(), baseTextColor);

                // strip out the expression
                var highlightText = match.Groups["text"].Value;
                var colorVal = match.Groups["color"].Value;

                Write(highlightText, colorVal);

                // remainder of string
                text = text[(match.Index + match.Value.Length)..];
            }

            Console.WriteLine();
        }

        #endregion

        #region Success, Error, Info, Warning Wrappers

        /// <summary>
        /// Writes a success line in green.
        /// </summary>
        /// <param name="text">The text to write.</param>
        public static void WriteSuccess(string text)
        {
            WriteLine(text, ConsoleColor.Green);
        }

        /// <summary>
        /// Writes an error line in red.
        /// </summary>
        /// <param name="text">The text to write.</param>
        public static void WriteError(string text)
        {
            WriteLine(text, ConsoleColor.Red);
        }

        /// <summary>
        /// Writes a warning line in dark yellow.
        /// </summary>
        /// <param name="text">The text to write.</param>
        public static void WriteWarning(string text)
        {
            WriteLine(text, ConsoleColor.DarkYellow);
        }

        /// <summary>
        /// Writes an informational line in dark cyan.
        /// </summary>
        /// <param name="text">The text to write.</param>
        public static void WriteInfo(string text)
        {
            WriteLine(text, ConsoleColor.DarkCyan);
        }

        [GeneratedRegex("\\[(?<color>.*?)\\](?<text>[^[]*)\\[/\\k<color>\\]", RegexOptions.IgnoreCase, "en-US")]
        private static partial Regex ColorBlockRegEx();

        #endregion

    }

}
