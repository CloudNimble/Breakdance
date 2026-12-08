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
        /// The names of the build output folders the upgrade skips.
        /// </summary>
        private static readonly HashSet<string> BuildOutputFolders = new(["bin", "obj"], StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The names of the item attributes that name a package.
        /// </summary>
        private static readonly string[] ItemNameAttributes = ["Include", "Update"];

        /// <summary>
        /// The names of the imported MSBuild files the upgrade changes besides project files.
        /// </summary>
        private static readonly HashSet<string> MSBuildFileNames = new(["Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"], StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The names of the MSBuild items that name a package: a reference, and a central package version.
        /// </summary>
        private static readonly string[] PackageItemNames = ["PackageReference", "PackageVersion"];

        #endregion

        #region Public Methods

        /// <summary>
        /// Replaces <see cref="LegacyPackageId"/> with <see cref="AssembliesPackageId"/> in an MSBuild file's text.
        /// </summary>
        /// <param name="text">The file's text.</param>
        /// <param name="updated">When this method returns <see langword="true"/>, the changed text; otherwise, <paramref name="text"/>.</param>
        /// <returns>
        /// <see langword="true"/> if the text had a <c>PackageReference</c> or <c>PackageVersion</c> item for <see cref="LegacyPackageId"/>; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="XmlException">
        /// <paramref name="text"/> is not well-formed XML.
        /// </exception>
        /// <remarks>
        /// <para>
        /// Each item keeps everything but its name, so its version stays exactly as written: a number, a property such as
        /// <c>$(BreakdanceVersion)</c>, a child element, a <c>VersionOverride</c>, or nothing under central package management,
        /// where <c>Directory.Packages.props</c> is changed the same way. When the file already has an item of that kind for
        /// <see cref="AssembliesPackageId"/>, the legacy item is removed instead.
        /// </para>
        /// <para>
        /// Only the package name changes; every other character of the file is kept.
        /// </para>
        /// </remarks>
        public static bool TryReplaceLegacyPackage(string text, out string updated)
        {
            updated = text;
            foreach (var itemName in PackageItemNames)
            {
                var hasAssemblies = FindItem(MSBuildText.Parse(updated), itemName, AssembliesPackageId) is not null;

                // One item changes per pass, and the text is parsed again, so every position comes from the current text.
                while (FindItem(MSBuildText.Parse(updated), itemName, LegacyPackageId) is { } legacy)
                {
                    updated = hasAssemblies
                        ? MSBuildText.Cut(updated, legacy)
                        : MSBuildText.SetAttributeValue(updated, legacy, ItemNameAttributes.First(name => IsPackage(legacy.Attribute(name)?.Value, LegacyPackageId)), AssembliesPackageId);
                }
            }

            return !ReferenceEquals(updated, text);
        }

        /// <summary>
        /// Asynchronously applies the BREAK7001 code fix to the solution, then replaces <see cref="LegacyPackageId"/> with
        /// <see cref="AssembliesPackageId"/>, at the same version, in every MSBuild file under the solution's folder.
        /// </summary>
        /// <param name="solutionPath">The path of the solution file.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests. The default is <see cref="CancellationToken.None"/>.</param>
        /// <returns>
        /// A task object that, when awaited, produces the paths of the files that were upgraded.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <c>dotnet format</c> failed. This exception is stored into the returned task.
        /// </exception>
        /// <exception cref="XmlException">
        /// An MSBuild file is not well-formed XML. Nothing has been changed. This exception is stored into the returned task.
        /// </exception>
        /// <remarks>
        /// <para>
        /// Every project file, <c>Directory.Build.props</c>, <c>Directory.Build.targets</c> and <c>Directory.Packages.props</c>
        /// under the solution's folder is read and its new text worked out first (<see cref="TryReplaceLegacyPackage"/>), so a
        /// file that cannot be parsed stops the upgrade before anything changes. The code fix runs next, because a class still
        /// deriving from <c>BreakdanceMSTestBase</c> stops compiling once the package is gone; it changes only C# files. Then the
        /// MSBuild files are written.
        /// </para>
        /// <para>
        /// The package is renamed in place rather than removed and added with <c>dotnet</c>, which cannot add a package whose
        /// version is an MSBuild property and would leave the project with neither package.
        /// </para>
        /// </remarks>
        public static async Task<IReadOnlyList<string>> UpgradeAsync(string solutionPath, CancellationToken cancellationToken = default)
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(solutionPath))!;

            var changes = new List<(string Path, string Text, bool HasByteOrderMark)>();
            foreach (var path in EnumerateMSBuildFiles(folder))
            {
                var text = MSBuildText.ReadFile(path, out var hasByteOrderMark);
                if (TryReplaceLegacyPackage(text, out var updated))
                {
                    changes.Add((path, updated, hasByteOrderMark));
                }
            }

            if (changes.Count == 0)
            {
                return [];
            }

            await RunAsync(folder, cancellationToken, "format", "analyzers", solutionPath, "--diagnostics", "BREAK7001", "--severity", "info").ConfigureAwait(false);

            foreach (var (path, text, hasByteOrderMark) in changes)
            {
                MSBuildText.WriteFile(path, text, hasByteOrderMark);
            }

            return changes.Select(change => change.Path).ToList();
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
            return EnumerateMSBuildFiles(folder).Where(TestAssemblyAttributeItems.TryRemoveFromFile).ToList();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Lists the MSBuild files under a folder the upgrade may change.
        /// </summary>
        /// <param name="folder">The solution's folder.</param>
        /// <returns>Every <c>*.csproj</c>, and every file named in <see cref="MSBuildFileNames"/>, outside <c>bin</c> and <c>obj</c>.</returns>
        private static IEnumerable<string> EnumerateMSBuildFiles(string folder) =>
            Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(path => MSBuildFileNames.Contains(Path.GetFileName(path)) || path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                .Where(path => !Path.GetRelativePath(folder, path).Split(Path.DirectorySeparatorChar).Any(segment => BuildOutputFolders.Contains(segment)));

        /// <summary>
        /// Finds the first item of a kind that names a package.
        /// </summary>
        /// <param name="document">The parsed file.</param>
        /// <param name="itemName">The item's name, such as <c>PackageReference</c>.</param>
        /// <param name="packageId">The package's id.</param>
        /// <returns>The item, or <see langword="null"/> when there is none.</returns>
        private static XElement FindItem(XDocument document, string itemName, string packageId) =>
            document.Descendants().FirstOrDefault(element => element.Name.LocalName == itemName
                && ItemNameAttributes.Any(name => IsPackage(element.Attribute(name)?.Value, packageId)));

        /// <summary>
        /// Determines whether an item's <c>Include</c> or <c>Update</c> names a package.
        /// </summary>
        /// <param name="value">The attribute's value, or <see langword="null"/> when the item does not have it.</param>
        /// <param name="packageId">The package's id.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="value"/> is <paramref name="packageId"/>, ignoring case and surrounding spaces, as NuGet does; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsPackage(string value, string packageId) =>
            value is not null && string.Equals(value.Trim(), packageId, StringComparison.OrdinalIgnoreCase);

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
