using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// Provides a generator driver with MSBuild properties as global options, and no options for individual files.
    /// This class cannot be inherited.
    /// </summary>
    internal sealed class BuildPropertyOptionsProvider : AnalyzerConfigOptionsProvider
    {

        #region Properties

        /// <inheritdoc />
        public override AnalyzerConfigOptions GlobalOptions { get; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BuildPropertyOptionsProvider"/> class with the specified MSBuild properties.
        /// </summary>
        /// <param name="buildProperties">The MSBuild property names, without the <c>build_property.</c> prefix, and their values.</param>
        public BuildPropertyOptionsProvider(IReadOnlyDictionary<string, string> buildProperties)
        {
            GlobalOptions = new BuildPropertyOptions(buildProperties);
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
        {
            return BuildPropertyOptions.Empty;
        }

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            return BuildPropertyOptions.Empty;
        }

        #endregion

    }

}
