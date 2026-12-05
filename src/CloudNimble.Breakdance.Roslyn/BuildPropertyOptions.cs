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
                .ToImmutableDictionary(property => BuildPropertyPrefix + property.Key, property => property.Value, KeyComparer);
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string value)
        {
            return _values.TryGetValue(key, out value);
        }

        #endregion

    }

}
