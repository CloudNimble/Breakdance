using System.Linq;
using BenchmarkDotNet.Attributes;
using CloudNimble.Breakdance.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Runs the Public API generator's build with no assembly marked, with one marked by a filter that selects no type, and with
    /// one marked for every type, to separate what a project pays for marking an assembly from what writing its report costs.
    /// </summary>
    /// <remarks>
    /// <c>None</c> builds no references-only compilation and runs no framework lookups. <c>NoTypes</c> pays for both and for
    /// walking the marked assembly's types, but formats none. <c>Assembly</c> also writes every public type of
    /// <c>CloudNimble.Breakdance.Assemblies</c>, so <c>Assembly</c> minus <c>NoTypes</c> is the cost of writing the report.
    /// </remarks>
    [MemoryDiagnoser]
    public class PublicApiGeneratorBenchmarks
    {

        #region Fields

        private CSharpCompilation _compilation = null!;
        private int _edit;
        private BenchmarkAnalyzerConfigOptionsProvider _options = null!;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the opt-in: <c>None</c>, <c>NoTypes</c> (a filter that matches no type), or <c>Assembly</c>.
        /// </summary>
        [Params("None", "NoTypes", "Assembly")]
        public string OptIn { get; set; } = null!;

        #endregion

        #region Public Methods

        /// <summary>
        /// Builds the compilation for the opt-in.
        /// </summary>
        [GlobalSetup]
        public void GlobalSetup()
        {
            var filter = OptIn switch
            {
                "None" => null,
                "NoTypes" => "Bench.Nothing.*",
                _ => BreakdancePublicApiGenerator.AllTypesFilter,
            };

            _compilation = BenchmarkCompilation.Create(classCount: 200, generatorCount: 20, filter);
            _options = new BenchmarkAnalyzerConfigOptionsProvider(BenchmarkCompilation.GetBuildProperties(isTestingPlatform: true));
        }

        /// <summary>
        /// A build: a new driver runs the Public API generator on a new compilation.
        /// </summary>
        /// <returns>The driver, so the work is not optimized away.</returns>
        [Benchmark]
        public GeneratorDriver Build() =>
            CSharpGeneratorDriver.Create(
                [new BreakdancePublicApiGenerator().AsSourceGenerator()],
                parseOptions: (CSharpParseOptions)_compilation.SyntaxTrees.First().Options,
                optionsProvider: _options)
            .RunGenerators(BenchmarkCompilation.Edit(_compilation, ++_edit, isGenerator: false));

        #endregion

    }

}
