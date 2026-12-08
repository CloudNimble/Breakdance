using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BenchmarkDotNet.Attributes;
using CloudNimble.Breakdance.DotHttp.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Runs the DotHttp source generator over every <c>.http</c> file in the DotHttp test suite: once for a build, and again
    /// after one file is edited.
    /// </summary>
    [MemoryDiagnoser]
    public class DotHttpGeneratorBenchmarks
    {

        #region Fields

        private CSharpCompilation _compilation = null!;
        private GeneratorDriver _driver = null!;
        private int _edit;
        private BenchmarkAdditionalText _edited = null!;
        private BenchmarkAdditionalText[] _files = null!;
        private BenchmarkAdditionalText _original = null!;

        #endregion

        #region Public Methods

        /// <summary>
        /// Reads the files and runs the generator once, so <see cref="Edit"/> starts from a warm pipeline.
        /// </summary>
        [GlobalSetup]
        public void GlobalSetup()
        {
            _files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "HttpFiles"), "*.http", SearchOption.AllDirectories)
                .Select(path => new BenchmarkAdditionalText(path, File.ReadAllText(path)))
                .ToArray();
            _original = _files[0];
            _edited = new BenchmarkAdditionalText(_original.Path, _original.GetText() + "\n# edited\n");

            _compilation = CSharpCompilation.Create(
                "Bench.Http",
                [CSharpSyntaxTree.ParseText(string.Empty)],
                [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            _driver = CreateDriver().RunGenerators(_compilation);
        }

        /// <summary>
        /// A build: a new driver parses every file and generates its tests.
        /// </summary>
        /// <returns>The driver, so the work is not optimized away.</returns>
        [Benchmark(Baseline = true)]
        public GeneratorDriver Build() => CreateDriver().RunGenerators(_compilation);

        /// <summary>
        /// One edit to one <c>.http</c> file, on a warm driver.
        /// </summary>
        /// <returns>The driver.</returns>
        [Benchmark]
        public GeneratorDriver Edit()
        {
            // Alternates between two versions of the file, so the file does not grow from one iteration to the next.
            var (current, next) = (_edit++ % 2) == 0 ? (_original, _edited) : (_edited, _original);
            return _driver = _driver.ReplaceAdditionalText(current, next).RunGenerators(_compilation);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates a driver for the DotHttp generator with every <c>.http</c> file as an additional file.
        /// </summary>
        /// <returns>The driver.</returns>
        private GeneratorDriver CreateDriver() =>
            CSharpGeneratorDriver.Create(
                [new DotHttpSourceGenerator().AsSourceGenerator()],
                additionalTexts: _files,
                optionsProvider: new BenchmarkAnalyzerConfigOptionsProvider(new Dictionary<string, string>()));

        #endregion

    }

}
