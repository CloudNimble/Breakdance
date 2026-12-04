using System.Linq;
using BenchmarkDotNet.Attributes;
using CloudNimble.Breakdance.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Runs Breakdance's two source generators the way the compiler does: once for a build, and again after each edit in the IDE.
    /// </summary>
    /// <remarks>
    /// The compilation has 200 classes, 20 of them with a baseline generator, and one Public API opt-in. <c>Edit</c> changes a
    /// method body in a class without a generator, which is the common keystroke: nothing Breakdance generates changes, so a
    /// well-cached pipeline should do almost no work. <c>EditGenerator</c> changes a class that has one.
    /// </remarks>
    [MemoryDiagnoser]
    public class BaselineGeneratorBenchmarks
    {

        #region Fields

        private CSharpCompilation _compilation = null!;
        private GeneratorDriver _driver = null!;
        private int _edit;
        private BenchmarkAnalyzerConfigOptionsProvider _options = null!;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the test platform: <c>MTP</c> for Microsoft.Testing.Platform, <c>VSTest</c> for a VSTest project whose
        /// entry point Breakdance took over.
        /// </summary>
        [Params("MTP", "VSTest")]
        public string Platform { get; set; } = null!;

        /// <summary>
        /// Gets or sets which generators run: <c>Baseline</c>, <c>PublicApi</c>, or <c>Both</c>, as in a real build.
        /// </summary>
        [Params("Baseline", "PublicApi", "Both")]
        public string Generators { get; set; } = null!;

        #endregion

        #region Public Methods

        /// <summary>
        /// Builds the compilation and runs the generators once, so the edit benchmarks start from a warm pipeline.
        /// </summary>
        [GlobalSetup]
        public void GlobalSetup()
        {
            _compilation = BenchmarkCompilation.Create(classCount: 200, generatorCount: 20);
            _options = new BenchmarkAnalyzerConfigOptionsProvider(BenchmarkCompilation.GetBuildProperties(Platform == "MTP"));
            _driver = CreateDriver().RunGenerators(_compilation);
        }

        /// <summary>
        /// A build: a new driver runs every stage of the generators on a new compilation.
        /// </summary>
        /// <returns>The driver, so the work is not optimized away.</returns>
        [Benchmark(Baseline = true)]
        public GeneratorDriver Build() => CreateDriver().RunGenerators(BenchmarkCompilation.Edit(_compilation, ++_edit, isGenerator: false));

        /// <summary>
        /// One keystroke in a class without a baseline generator, on a warm driver.
        /// </summary>
        /// <returns>The driver.</returns>
        [Benchmark]
        public GeneratorDriver Edit() => _driver = _driver.RunGenerators(BenchmarkCompilation.Edit(_compilation, ++_edit, isGenerator: false));

        /// <summary>
        /// The same keystroke with no generators: parsing the edited file, replacing it in the compilation, and the first type
        /// lookup on the new compilation, which whichever compiler component asks first pays. The edit benchmarks' time above
        /// this is the generators' own.
        /// </summary>
        /// <returns>The looked-up type, so the work is not optimized away.</returns>
        [Benchmark]
        public INamedTypeSymbol EditWithoutGenerators() =>
            BenchmarkCompilation.Edit(_compilation, ++_edit, isGenerator: false).GetTypeByMetadataName(BreakdanceBaselineGenerator.BaselineAttributeName);

        /// <summary>
        /// One keystroke in a class with a baseline generator, on a warm driver.
        /// </summary>
        /// <returns>The driver.</returns>
        [Benchmark]
        public GeneratorDriver EditGenerator() => _driver = _driver.RunGenerators(BenchmarkCompilation.Edit(_compilation, ++_edit, isGenerator: true));

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates a driver for both Breakdance generators with the project's build properties.
        /// </summary>
        /// <returns>The driver.</returns>
        private GeneratorDriver CreateDriver()
        {
            IIncrementalGenerator[] generators = Generators switch
            {
                "Baseline" => [new BreakdanceBaselineGenerator()],
                "PublicApi" => [new BreakdancePublicApiGenerator()],
                _ => [new BreakdanceBaselineGenerator(), new BreakdancePublicApiGenerator()],
            };

            return CSharpGeneratorDriver.Create(
                generators.Select(GeneratorExtensions.AsSourceGenerator),
                parseOptions: (CSharpParseOptions)_compilation.SyntaxTrees.First().Options,
                optionsProvider: _options);
        }

        #endregion

    }

}
