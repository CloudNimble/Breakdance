using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Runs a <c>dotnet</c> command that must succeed. This class cannot be inherited.
    /// </summary>
    internal static class DotNetCommand
    {

        #region Public Methods

        /// <summary>
        /// Asynchronously runs a <c>dotnet</c> command that must succeed.
        /// </summary>
        /// <param name="folder">The folder to run the command in.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests, which stops waiting for the command.</param>
        /// <param name="arguments">An array that contains the arguments to pass to <c>dotnet</c>.</param>
        /// <returns>
        /// A task that represents the asynchronous command.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The command exited with a code other than 0. The message includes everything the command wrote. This exception is
        /// stored into the returned task.
        /// </exception>
        public static async Task RunAsync(string folder, CancellationToken cancellationToken, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo(BaselineGenerationRunner.GetDotNetPath())
            {
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                WorkingDirectory = folder,
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            // RegisterDefaults points this process at one MSBuild. A child dotnet has to pick its own, or restore fails.
            foreach (var key in startInfo.Environment.Keys.Where(key => key.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                startInfo.Environment.Remove(key);
            }

            startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
            startInfo.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "false";

            using var process = Process.Start(startInfo)!;
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                var command = string.Join(" ", arguments);
                var written = await output.ConfigureAwait(false) + await error.ConfigureAwait(false);
                throw new InvalidOperationException($"'dotnet {command}' failed with exit code {process.ExitCode}:{Environment.NewLine}{written}");
            }
        }

        #endregion

    }

}
