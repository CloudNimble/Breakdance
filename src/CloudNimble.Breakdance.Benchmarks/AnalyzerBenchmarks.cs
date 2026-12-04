using System.Collections.Immutable;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using CloudNimble.Breakdance.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Runs Breakdance's analyzers over a whole test project, as a build or the IDE's full-solution analysis does.
    /// </summary>
    /// <remarks>
    /// Both analyzers register symbol actions that run for every method or type, so their cost grows with the project, not
    /// with how many baseline generators it has. Running analyzers binds the compilation again, so most of each number is
    /// Roslyn's: <see cref="Empty"/> is that floor, and a Breakdance analyzer's own cost is its time minus the floor's.
    /// </remarks>
    [MemoryDiagnoser]
    public class AnalyzerBenchmarks
    {

        #region Fields

        private CSharpCompilation _compilation = null!;
        private AnalyzerOptions _options = null!;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the number of classes in the project.
        /// </summary>
        [Params(200, 2000)]
        public int Classes { get; set; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Builds and binds the compilation.
        /// </summary>
        [GlobalSetup]
        public void GlobalSetup()
        {
            _compilation = BenchmarkCompilation.Create(Classes, generatorCount: Classes / 10);
            _compilation.GetDiagnostics();
            _options = new AnalyzerOptions([], new BenchmarkAnalyzerConfigOptionsProvider(BenchmarkCompilation.GetBuildProperties(isTestingPlatform: true)));
        }

        /// <summary>
        /// The analyzer driver on its own: an analyzer with the same kinds of callbacks that does nothing in them.
        /// </summary>
        /// <returns>The diagnostics, always none.</returns>
        [Benchmark(Baseline = true)]
        public Task<ImmutableArray<Diagnostic>> Empty() => Run(new EmptyAnalyzer());

        /// <summary>
        /// <c>BreakdanceBaselineAnalyzer</c>: checks the parameters of every method marked as a baseline generator.
        /// </summary>
        /// <returns>The diagnostics.</returns>
        [Benchmark]
        public Task<ImmutableArray<Diagnostic>> BaselineAnalyzer() => Run(new BreakdanceBaselineAnalyzer());

        /// <summary>
        /// <c>BreakdancePublicApiAttributeAnalyzer</c>: checks every <c>BreakdancePublicApi</c> attribute on every type.
        /// </summary>
        /// <returns>The diagnostics.</returns>
        [Benchmark]
        public Task<ImmutableArray<Diagnostic>> PublicApiAttributeAnalyzer() => Run(new BreakdancePublicApiAttributeAnalyzer());

        #endregion

        #region Private Methods

        /// <summary>
        /// Runs one analyzer over the compilation.
        /// </summary>
        /// <param name="analyzer">The analyzer.</param>
        /// <returns>The diagnostics it reports.</returns>
        private Task<ImmutableArray<Diagnostic>> Run(DiagnosticAnalyzer analyzer) =>
            _compilation.WithAnalyzers([analyzer], _options).GetAnalyzerDiagnosticsAsync();

        #endregion

    }

}
