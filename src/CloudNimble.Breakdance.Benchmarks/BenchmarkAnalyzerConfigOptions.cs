using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Analyzer config options read from a fixed set of <c>build_property.*</c> and <c>build_metadata.*</c> values, the way
    /// MSBuild hands <c>CompilerVisibleProperty</c> items to the compiler.
    /// </summary>
    /// <param name="values">The option keys and values.</param>
    public sealed class BenchmarkAnalyzerConfigOptions(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
    {

        #region Public Methods

        /// <inheritdoc />
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string value) => values.TryGetValue(key, out value);

        #endregion

    }

}
