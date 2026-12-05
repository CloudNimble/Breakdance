using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// Gives a generator driver MSBuild properties as global options, with no options for individual files.
    /// </summary>
    internal sealed class BuildPropertyOptionsProvider : AnalyzerConfigOptionsProvider
    {

        #region Properties

        /// <inheritdoc />
        public override AnalyzerConfigOptions GlobalOptions { get; }

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a provider for MSBuild property names and values.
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
