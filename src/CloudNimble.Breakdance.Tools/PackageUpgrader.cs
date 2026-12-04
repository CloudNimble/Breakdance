using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Moves a solution off <c>Breakdance.Extensions.MSTest2</c>, which Breakdance replaced with generated code.
    /// </summary>
    public static class PackageUpgrader
    {

        #region Fields

        /// <summary>
        /// The package that replaces <see cref="LegacyPackageId"/>, which a project may have had only through it.
        /// </summary>
        public const string AssembliesPackageId = "Breakdance.Assemblies";

        /// <summary>
        /// The package the upgrade removes.
        /// </summary>
        public const string LegacyPackageId = "Breakdance.Extensions.MSTest2";

        #endregion

        #region Public Methods

        /// <summary>
        /// Applies the BREAK7001 code fix to the solution, then replaces <see cref="LegacyPackageId"/> with
        /// <see cref="AssembliesPackageId"/>, at the same version, in every project file under the solution's folder.
        /// </summary>
        /// <param name="solutionPath">The solution file.</param>
        /// <param name="cancellationToken">Stops the upgrade.</param>
        /// <returns>The project files that were upgraded.</returns>
        /// <exception cref="InvalidOperationException">A <c>dotnet</c> command failed.</exception>
        /// <remarks>
        /// The code fix runs first, because a class still deriving from <c>BreakdanceMSTestBase</c> stops compiling once the package
        /// is gone. A reference in an imported file, such as <c>Directory.Build.props</c>, is not changed.
        /// </remarks>
        public static async Task<IReadOnlyList<string>> UpgradeAsync(string solutionPath, CancellationToken cancellationToken = default)
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
            await RunAsync(folder, cancellationToken, "format", "analyzers", solutionPath, "--diagnostics", "BREAK7001", "--severity", "info").ConfigureAwait(false);

            var upgraded = new List<string>();
            foreach (var project in Directory.EnumerateFiles(folder, "*.csproj", SearchOption.AllDirectories))
            {
                var references = XDocument.Load(project)
                    .Descendants("PackageReference")
                    .ToLookup(reference => reference.Attribute("Include")?.Value, StringComparer.OrdinalIgnoreCase);
                if (references[LegacyPackageId].FirstOrDefault() is not { } legacy)
                {
                    continue;
                }

                await RunAsync(folder, cancellationToken, "remove", project, "package", LegacyPackageId).ConfigureAwait(false);
                if (!references.Contains(AssembliesPackageId))
                {
                    string[] version = legacy.Attribute("Version")?.Value is { } value ? ["--version", value] : [];
                    await RunAsync(folder, cancellationToken, ["add", project, "package", AssembliesPackageId, .. version]).ConfigureAwait(false);
                }

                upgraded.Add(project);
            }

            return upgraded;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Runs a <c>dotnet</c> command that must succeed.
        /// </summary>
        /// <param name="folder">The folder to run in.</param>
        /// <param name="cancellationToken">Stops waiting for the command.</param>
        /// <param name="arguments">The arguments.</param>
        /// <returns>A task that completes when the command has succeeded.</returns>
        /// <exception cref="InvalidOperationException">The command exited with a code other than 0.</exception>
        private static async Task RunAsync(string folder, CancellationToken cancellationToken, params string[] arguments)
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
