using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Provides a method that generates the baselines of the Breakdance test projects in a solution by running <c>dotnet test</c>
    /// on it once. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// <para>
    /// In Microsoft.Testing.Platform mode the command is <c>dotnet test --solution &lt;solution&gt; -c &lt;configuration&gt;
    /// -p:BreakdanceGenerate=true --output Detailed --show-stdout All --breakdance-generate</c>. The MSBuild property makes the
    /// Breakdance targets add a filter so only generated wrapper tests run; the option is how those wrappers see that generation
    /// was requested. Detailed output and <c>--show-stdout All</c> keep each wrapper's OK and FAIL lines in the streamed output.
    /// A test application that does not use Breakdance rejects the unknown option with exit code 5 before running any test.
    /// </para>
    /// <para>
    /// In VSTest mode, which rejects that option, the command is <c>dotnet test &lt;solution&gt; -c &lt;configuration&gt;
    /// -p:BreakdanceGenerate=true --logger "console;verbosity=detailed"</c>. The targets run every test and set
    /// <c>BREAKDANCE_GENERATE</c>, so the wrappers write baselines and the project's other tests still run. The detailed logger
    /// prints the generate lines that the default logger leaves out.
    /// </para>
    /// <para>
    /// Either way the <c>dotnet test</c> exit code does not say whether generation worked, so the result is read from the summary
    /// line each test application's generated code writes. Output is streamed to the console as it arrives.
    /// </para>
    /// </remarks>
    public static class BaselineGenerationRunner
    {

        #region Fields

        /// <summary>
        /// Specifies the start of the summary line a test application writes when any of its generators failed.
        /// </summary>
        public const string FailedPrefix = "[Breakdance] Baseline generation FAILED for ";

        /// <summary>
        /// Specifies the Microsoft.Testing.Platform option that runs the baseline generators instead of the tests.
        /// </summary>
        public const string GenerateOption = "--breakdance-generate";

        /// <summary>
        /// Specifies the MSBuild property that asks the build integration to generate baselines, for VSTest mode.
        /// </summary>
        public const string GenerateProperty = "-p:BreakdanceGenerate=true";

        /// <summary>
        /// Specifies the start of the summary line a test application writes when all of its generators succeeded.
        /// </summary>
        public const string SucceededPrefix = "[Breakdance] Baseline generation succeeded for ";

        #endregion

        #region Public Methods

        /// <summary>
        /// Asynchronously runs <c>dotnet test</c> on a solution with baseline generation turned on.
        /// </summary>
        /// <param name="solutionPath">The path of the solution file (<c>.sln</c>, <c>.slnx</c>, or <c>.slnf</c>).</param>
        /// <param name="configuration">The build configuration, such as <c>Debug</c>.</param>
        /// <param name="useTestingPlatform"><see langword="true"/> if <c>dotnet test</c> runs in Microsoft.Testing.Platform mode; <see langword="false"/> if it runs in VSTest mode. <see cref="TestRunnerDetector"/> tells which.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests. Cancelling stops waiting and ends the process tree.</param>
        /// <returns>
        /// A task object that, when awaited, produces the <c>dotnet test</c> exit code and the test applications whose baseline
        /// generation succeeded or failed, each named as <c>Assembly (tfm)</c>.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="solutionPath"/> or <paramref name="configuration"/> is <see langword="null"/>, empty, or whitespace.
        /// </exception>
        /// <exception cref="FileNotFoundException">
        /// <paramref name="solutionPath"/> does not exist.
        /// </exception>
        public static async Task<(int ExitCode, IReadOnlyList<string> Succeeded, IReadOnlyList<string> Failed)> RunAsync(
            string solutionPath, string configuration, bool useTestingPlatform, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(solutionPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(configuration);

            if (!File.Exists(solutionPath))
            {
                throw new FileNotFoundException("The solution does not exist.", solutionPath);
            }

            var fullPath = Path.GetFullPath(solutionPath);
            var startInfo = new ProcessStartInfo(GetDotNetPath())
            {
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(fullPath),
            };

            startInfo.ArgumentList.Add("test");
            if (useTestingPlatform)
            {
                startInfo.ArgumentList.Add("--solution");
            }

            startInfo.ArgumentList.Add(fullPath);
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(configuration);
            startInfo.ArgumentList.Add(GenerateProperty);
            if (useTestingPlatform)
            {
                startInfo.ArgumentList.Add("--output");
                startInfo.ArgumentList.Add("Detailed");
                startInfo.ArgumentList.Add("--show-stdout");
                startInfo.ArgumentList.Add("All");
                startInfo.ArgumentList.Add(GenerateOption);
            }
            else
            {
                startInfo.ArgumentList.Add("--logger");
                startInfo.ArgumentList.Add("console;verbosity=detailed");
            }

            var succeeded = new List<string>();
            var failed = new List<string>();
            using var process = new Process { StartInfo = startInfo };
            process.OutputDataReceived += (_, e) => WriteLine(Console.Out, e.Data, succeeded, failed);
            process.ErrorDataReceived += (_, e) => WriteLine(Console.Error, e.Data, succeeded, failed);

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            try
            {
                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            // dotnet test repeats the output of a test application that exits with a non-zero code in its summary, so a line can
            // appear twice.
            lock (succeeded)
            {
                return (process.ExitCode, succeeded.Distinct().ToArray(), failed.Distinct().ToArray());
            }
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Gets the <c>dotnet</c> host to run: the one running this tool when the SDK says which it is, otherwise <c>dotnet</c>
        /// from the <c>PATH</c>.
        /// </summary>
        /// <returns>
        /// The path of the host from <c>DOTNET_HOST_PATH</c> when that file exists; otherwise, the command name <c>dotnet</c>.
        /// </returns>
        internal static string GetDotNetPath() =>
            Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } hostPath && File.Exists(hostPath) ? hostPath : "dotnet";

        #endregion

        #region Private Methods

        /// <summary>
        /// Gets the test application named in a summary line.
        /// </summary>
        /// <param name="line">The output line to read.</param>
        /// <param name="prefix">The start of the summary line, <see cref="SucceededPrefix"/> or <see cref="FailedPrefix"/>.</param>
        /// <returns>
        /// The <c>Assembly (tfm)</c> text, or <see langword="null"/> when the line is not that summary line.
        /// </returns>
        private static string GetApplication(string line, string prefix)
        {
            var start = line.IndexOf(prefix, StringComparison.Ordinal);
            return start < 0 ? null : line[(start + prefix.Length)..].TrimEnd().TrimEnd('.');
        }

        /// <summary>
        /// Writes one line of the child process's output and records the test applications' baseline generation results.
        /// </summary>
        /// <param name="writer">The console stream to write to.</param>
        /// <param name="line">The line, or <see langword="null"/> when the stream has ended.</param>
        /// <param name="succeeded">The list that receives the test applications whose generation succeeded. It is also the lock for both lists.</param>
        /// <param name="failed">The list that receives the test applications whose generation failed.</param>
        private static void WriteLine(TextWriter writer, string line, List<string> succeeded, List<string> failed)
        {
            if (line is null)
            {
                return;
            }

            writer.WriteLine(line);
            lock (succeeded)
            {
                if (GetApplication(line, SucceededPrefix) is { } succeededApplication)
                {
                    succeeded.Add(succeededApplication);
                }
                else if (GetApplication(line, FailedPrefix) is { } failedApplication)
                {
                    failed.Add(failedApplication);
                }
            }
        }

        #endregion

    }

}
