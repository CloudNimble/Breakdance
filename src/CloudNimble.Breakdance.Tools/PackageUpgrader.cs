using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using CloudNimble.Breakdance.Analyzers;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Provides methods that move a solution off what Breakdance 10 replaced: <c>Breakdance.Extensions.MSTest2</c>, which
    /// generated code replaces, and the <c>[BreakdanceTestAssembly]</c> marker, which nothing reads anymore. This class cannot
    /// be inherited.
    /// </summary>
    public static class PackageUpgrader
    {

        #region Fields

        /// <summary>
        /// Specifies the package that replaces <see cref="LegacyPackageId"/>, which a project may have had only through it.
        /// </summary>
        public const string AssembliesPackageId = "Breakdance.Assemblies";

        /// <summary>
        /// Specifies the package the upgrade removes.
        /// </summary>
        public const string LegacyPackageId = "Breakdance.Extensions.MSTest2";

        /// <summary>
        /// The names of the build output folders <see cref="RemoveTestAssemblyAttributes"/> skips.
        /// </summary>
        private static readonly HashSet<string> BuildOutputFolders = new(["bin", "obj"], StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The names of the imported MSBuild files <see cref="RemoveTestAssemblyAttributes"/> changes besides project files.
        /// </summary>
        private static readonly HashSet<string> MSBuildFileNames = new(["Directory.Build.props", "Directory.Build.targets"], StringComparer.OrdinalIgnoreCase);

        #endregion

        #region Public Methods

        /// <summary>
        /// Asynchronously applies the BREAK7001 code fix to the solution, then replaces <see cref="LegacyPackageId"/> with
        /// <see cref="AssembliesPackageId"/>, at the same version, in every project file under the solution's folder.
        /// </summary>
        /// <param name="solutionPath">The path of the solution file.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests. The default is <see cref="CancellationToken.None"/>.</param>
        /// <returns>
        /// A task object that, when awaited, produces the paths of the project files that were upgraded.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// A <c>dotnet</c> command failed. This exception is stored into the returned task.
        /// </exception>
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

        /// <summary>
        /// Removes the <c>&lt;AssemblyAttribute&gt;</c> items that add the obsolete <c>[BreakdanceTestAssembly]</c> from every project
        /// file, <c>Directory.Build.props</c> and <c>Directory.Build.targets</c> under the solution's folder.
        /// </summary>
        /// <param name="solutionPath">The path of the solution file.</param>
        /// <returns>
        /// The paths of the files that had an item and were rewritten.
        /// </returns>
        /// <exception cref="IOException">
        /// A file could not be read or written.
        /// </exception>
        /// <exception cref="XmlException">
        /// A file is not well-formed XML.
        /// </exception>
        /// <remarks>
        /// The attribute fails the build with BREAK7002. Its code fix removes the item in the IDE, but <c>dotnet format</c> cannot
        /// change a project file, so this is how a whole solution is fixed from the command line. An attribute written in a C#
        /// file is reported on that line, where the code fix removes it. Files under <c>bin</c> and <c>obj</c> are skipped.
        /// </remarks>
        public static IReadOnlyList<string> RemoveTestAssemblyAttributes(string solutionPath)
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;
            return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(path => MSBuildFileNames.Contains(Path.GetFileName(path)) || path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                .Where(path => !Path.GetRelativePath(folder, path).Split(Path.DirectorySeparatorChar).Any(segment => BuildOutputFolders.Contains(segment)))
                .Where(TestAssemblyAttributeItems.TryRemoveFromFile)
                .ToList();
        }

        #endregion

        #region Private Methods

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
