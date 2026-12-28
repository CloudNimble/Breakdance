using BenchmarkDotNet.Attributes;
using CloudNimble.Breakdance.Assemblies;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Builds the Public API report every generated <c>PublicApi_Current_MatchesBaseline</c> test and every baseline writer builds.
    /// </summary>
    /// <remarks>
    /// The assembly is <c>CloudNimble.Breakdance.Assemblies</c> itself, about 140 public types. The filtered report selects
    /// the attribute types with a wildcard, so it measures the filter as well as the reflection.
    /// </remarks>
    [MemoryDiagnoser]
    public class PublicApiReportBenchmarks
    {

        #region Fields

        private readonly string _assemblyPath = typeof(PublicApiBaselineHelpers).Assembly.Location;

        #endregion

        #region Public Methods

        /// <summary>
        /// The report for every public type.
        /// </summary>
        /// <returns>The report.</returns>
        [Benchmark(Baseline = true)]
        public string AllTypes() => PublicApiBaselineHelpers.GetReport(_assemblyPath, PublicApiBaselineHelpers.AllTypesFilter);

        /// <summary>
        /// The report for the types two wildcard patterns select.
        /// </summary>
        /// <returns>The report.</returns>
        [Benchmark]
        public string Filtered() => PublicApiBaselineHelpers.GetReport(_assemblyPath, "CloudNimble.Breakdance.Assemblies.Breakdance*Attribute,CloudNimble.Breakdance.Assemblies.PublicApi*");

        #endregion

    }

}
