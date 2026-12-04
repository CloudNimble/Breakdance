using System;
using System.IO;
using BenchmarkDotNet.Attributes;
using CloudNimble.Breakdance.DotHttp;
using CloudNimble.Breakdance.DotHttp.Models;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Parses one <c>.http</c> file, the work the DotHttp generator does for every file on every build.
    /// </summary>
    /// <remarks>
    /// The files are the ones <c>CloudNimble.Breakdance.Tests.DotHttp</c> uses: simple and chained requests, edge cases, and a
    /// file taken from a real repository.
    /// </remarks>
    [MemoryDiagnoser]
    public class DotHttpParserBenchmarks
    {

        #region Fields

        private string _content = null!;
        private readonly DotHttpFileParser _parser = new();

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the <c>.http</c> file under <c>HttpFiles</c>.
        /// </summary>
        [Params("simple-requests.http", "chained-requests.http", "edge-cases.http", "RealWorld/keycloak-oauth-flow.http")]
        public string File { get; set; } = null!;

        #endregion

        #region Public Methods

        /// <summary>
        /// Reads the file.
        /// </summary>
        [GlobalSetup]
        public void GlobalSetup() => _content = System.IO.File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HttpFiles", File));

        /// <summary>
        /// Parses the file.
        /// </summary>
        /// <returns>The parsed file.</returns>
        [Benchmark]
        public DotHttpFile Parse() => _parser.Parse(_content, File);

        #endregion

    }

}
