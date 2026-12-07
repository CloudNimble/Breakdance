using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// Analyzer config options that hold MSBuild properties under their <c>build_property.</c> keys, the way the compiler receives
    /// properties a project lists as <c>CompilerVisibleProperty</c> items.
    /// </summary>
    /// <remarks>
    /// MSBuild writes those properties, unescaped, into a generated <c>.editorconfig</c>, and the compiler reads each value only up
    /// to its first <c>#</c> or <c>;</c>, which start a comment, and trims it (Roslyn's <c>AnalyzerConfig</c> property pattern).
    /// Values are read the same way here, so a generator sees in a test what it sees in a build.
    /// </remarks>
    internal sealed class BuildPropertyOptions : AnalyzerConfigOptions
    {

        #region Fields

        /// <summary>
        /// The prefix the compiler puts before the name of each MSBuild property.
        /// </summary>
        public const string BuildPropertyPrefix = "build_property.";

        /// <summary>
        /// Options with no properties, for source files and additional texts.
        /// </summary>
        public static readonly BuildPropertyOptions Empty = new(null);

        /// <summary>
        /// The characters that start a comment in an analyzer config line.
        /// </summary>
        private static readonly char[] CommentStarts = ['#', ';'];

        /// <summary>
        /// The characters that end a line in an analyzer config file.
        /// </summary>
        private static readonly char[] LineEnds = ['\r', '\n'];

        private readonly ImmutableDictionary<string, string> _values;

        #endregion

        #region Properties

        /// <inheritdoc />
        public override IEnumerable<string> Keys => _values.Keys;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates options from MSBuild property names and values.
        /// </summary>
        /// <param name="buildProperties">The MSBuild property names, without the prefix, and their values.</param>
        public BuildPropertyOptions(IReadOnlyDictionary<string, string> buildProperties)
        {
            _values = (buildProperties ?? ImmutableDictionary<string, string>.Empty)
                .ToImmutableDictionary(property => BuildPropertyPrefix + property.Key, property => ReadAsTheCompilerDoes(property.Value), KeyComparer);
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string value)
        {
            return _values.TryGetValue(key, out value);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reads a property value the way the compiler reads it from the <c>.editorconfig</c> MSBuild generates.
        /// </summary>
        /// <param name="value">The value as MSBuild has it.</param>
        /// <returns>The first line, up to its first <c>#</c> or <c>;</c>, trimmed.</returns>
        private static string ReadAsTheCompilerDoes(string value)
        {
            if (value is null)
            {
                return string.Empty;
            }

            var lineEnd = value.IndexOfAny(LineEnds);
            var line = lineEnd >= 0 ? value.Substring(0, lineEnd) : value;
            var comment = line.IndexOfAny(CommentStarts);
            return (comment >= 0 ? line.Substring(0, comment) : line).Trim();
        }

        #endregion

    }

}
