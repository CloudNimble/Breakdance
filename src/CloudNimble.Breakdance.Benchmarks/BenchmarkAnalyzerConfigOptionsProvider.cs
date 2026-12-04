using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Gives a generator or analyzer the same global options for the compilation, every syntax tree, and every additional file.
    /// </summary>
    /// <param name="globalValues">The <c>build_property.*</c> values.</param>
    public sealed class BenchmarkAnalyzerConfigOptionsProvider(IReadOnlyDictionary<string, string> globalValues) : AnalyzerConfigOptionsProvider
    {

        #region Fields

        private readonly BenchmarkAnalyzerConfigOptions _options = new(globalValues);

        #endregion

        #region Properties

        /// <inheritdoc />
        public override AnalyzerConfigOptions GlobalOptions => _options;

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _options;

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _options;

        #endregion

    }

}
