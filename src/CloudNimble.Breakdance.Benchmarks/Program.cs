using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Entry point for BenchmarkDotNet.
    /// </summary>
    /// <example>
    /// <code>
    /// dotnet run -c Release -f net11.0 --project CloudNimble.Breakdance.Benchmarks -- --filter *DotHttp*
    /// </code>
    /// </example>
    public static class Program
    {

        #region Public Methods

        /// <summary>
        /// Runs the benchmarks the arguments select.
        /// </summary>
        /// <param name="args">Command-line arguments forwarded to BenchmarkDotNet.</param>
        /// <returns>The BenchmarkDotNet exit code.</returns>
        public static int Main(string[] args)
        {
            var config = ManualConfig.Create(DefaultConfig.Instance)
                .AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance))
                .HideColumns("Job");
            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
            return 0;
        }

        #endregion

    }

}
