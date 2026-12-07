using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Provides methods that write and read Public API surface baselines that are portable between machines. This class cannot
    /// be inherited.
    /// </summary>
    /// <example>
    /// A test project that references <c>MyLib</c> with <c>BreakdancePublicApi="Assembly"</c> on its <c>ProjectReference</c>
    /// gets a generated test and a generated baseline writer, which use the report Breakdance writes at compile time; run
    /// <c>dotnet test -p:BreakdanceGenerate=true</c> to write the baseline. To keep a baseline of the reflection report instead, in a test
    /// of your own and a file of your own:
    /// <code>
    /// [BreakdanceBaseline(PerTfm = true)]
    /// public void WriteMyLibReflectionReport(string projectPath, string tfm)
    /// {
    ///     File.WriteAllText(Path.Combine(projectPath, "Baselines", tfm, "MyLib.Reflection.txt"),
    ///         PublicApiBaselineHelpers.GetReport(Path.Combine(AppContext.BaseDirectory, "MyLib.dll"), "Assembly"));
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// <para>
    /// Baselines live at <c>Baselines/&lt;tfm&gt;/&lt;assembly name&gt;.txt</c> in the test project, and the Breakdance build
    /// integration copies the <c>Baselines</c> folder to the output directory, so tests read them next to the test assembly.
    /// </para>
    /// <para>
    /// Unlike <see cref="PublicApiHelpers.GetPublicApiSurfaceReport(string)"/>, the report header holds the assembly's file name
    /// instead of the path it was loaded from, and lines end with <c>\n</c> on every platform.
    /// </para>
    /// </remarks>
    public static class PublicApiBaselineHelpers
    {

        #region Fields

        /// <summary>
        /// Represents the filter value that selects every type in the assembly.
        /// </summary>
        public const string AllTypesFilter = "Assembly";

        /// <summary>
        /// Represents the folder, relative to the test project and to its output directory, that holds the baselines.
        /// </summary>
        public const string BaselinesFolderName = "Baselines";

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets the path of the baseline for one assembly and target framework.
        /// </summary>
        /// <param name="rootPath">The test project directory, or the test output directory.</param>
        /// <param name="targetFramework">The target framework moniker, such as <c>net10.0</c>.</param>
        /// <param name="assemblyFileName">The file name of the assembly the baseline describes, such as <c>MyLib.dll</c>.</param>
        /// <returns>
        /// The path <c>&lt;rootPath&gt;/Baselines/&lt;targetFramework&gt;/&lt;assembly name&gt;.txt</c>.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="rootPath"/>, <paramref name="targetFramework"/>, or <paramref name="assemblyFileName"/> is <see langword="null"/>, empty, or only white space.</exception>
        public static string GetBaselinePath(string rootPath, string targetFramework, string assemblyFileName)
        {
            Ensure.ArgumentNotNullOrWhiteSpace(rootPath, nameof(rootPath));
            Ensure.ArgumentNotNullOrWhiteSpace(targetFramework, nameof(targetFramework));
            Ensure.ArgumentNotNullOrWhiteSpace(assemblyFileName, nameof(assemblyFileName));

            return Path.Combine(rootPath, BaselinesFolderName, targetFramework, Path.GetFileNameWithoutExtension(assemblyFileName) + ".txt");
        }

        /// <summary>
        /// Builds the Public API surface report for an assembly, limited to the types a filter selects.
        /// </summary>
        /// <param name="assemblyPath">The full path to the assembly.</param>
        /// <param name="filter">
        /// <see cref="AllTypesFilter"/> for every type, or comma-separated full type names where <c>*</c> matches any characters,
        /// such as <c>MyLib.Models.*,MyLib.Widget</c>. Matching is case-sensitive.
        /// </param>
        /// <returns>
        /// The report, with <c>\n</c> line endings.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="assemblyPath"/> or <paramref name="filter"/> is <see langword="null"/>, empty, or only white space.
        /// -or-
        /// <paramref name="filter"/> contains an empty entry.
        /// </exception>
        /// <exception cref="FileNotFoundException">The assembly does not exist.</exception>
        /// <exception cref="InvalidOperationException">The assembly could not be loaded, or the filter selected no public types.</exception>
        public static string GetReport(string assemblyPath, string filter)
        {
            Ensure.ArgumentNotNullOrWhiteSpace(assemblyPath, nameof(assemblyPath));
            Ensure.ArgumentNotNullOrWhiteSpace(filter, nameof(filter));

            if (!File.Exists(assemblyPath))
            {
                throw new FileNotFoundException($"The assembly '{assemblyPath}' was not found.", assemblyPath);
            }

            var typeFilter = CreateTypeFilter(filter);
            var report = PublicApiHelpers.BuildReport(Path.GetFileName(assemblyPath), PublicApiHelpers.GenerateTypeDefinitionsForAssembly(assemblyPath, typeFilter));
            if (string.IsNullOrWhiteSpace(report))
            {
                throw new InvalidOperationException($"No public types were found in '{assemblyPath}' for the filter '{filter}'. " +
                    "Either the assembly could not be loaded (the reason is written to the console) or the filter matched nothing.");
            }

            return NormalizeLineEndings(report);
        }

        /// <summary>
        /// Reads the baseline for one assembly and target framework.
        /// </summary>
        /// <param name="rootPath">The test output directory, or the test project directory.</param>
        /// <param name="targetFramework">The target framework moniker, such as <c>net10.0</c>.</param>
        /// <param name="assemblyFileName">The file name of the assembly the baseline describes, such as <c>MyLib.dll</c>.</param>
        /// <returns>
        /// The baseline, with <c>\n</c> line endings.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="rootPath"/>, <paramref name="targetFramework"/>, or <paramref name="assemblyFileName"/> is <see langword="null"/>, empty, or only white space.</exception>
        /// <exception cref="FileNotFoundException">The baseline does not exist.</exception>
        public static string ReadBaseline(string rootPath, string targetFramework, string assemblyFileName)
        {
            var baselinePath = GetBaselinePath(rootPath, targetFramework, assemblyFileName);
            if (!File.Exists(baselinePath))
            {
                throw new FileNotFoundException($"The Public API baseline for '{assemblyFileName}' on {targetFramework} was not found at '{baselinePath}'. " +
                    "Generate it with 'dotnet test -p:BreakdanceGenerate=true'.", baselinePath);
            }

            return NormalizeLineEndings(File.ReadAllText(baselinePath));
        }

        /// <summary>
        /// Writes the reflection report of an assembly that sits in the test output directory to its baseline path.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        /// <param name="targetFramework">The target framework moniker, such as <c>net10.0</c>.</param>
        /// <param name="assemblyFileName">The file name of the assembly in <see cref="AppContext.BaseDirectory"/>, such as <c>MyLib.dll</c>.</param>
        /// <param name="filter">The type filter; see <see cref="GetReport(string, string)"/>.</param>
        /// <returns>
        /// The path of the baseline that was written.
        /// </returns>
        /// <remarks>
        /// Do not use it for an assembly marked with <c>BreakdancePublicApi</c>: the generated test compares the report written at
        /// compile time with the same file, and the two reports differ. Breakdance writes that baseline itself (<see cref="WriteReport"/>).
        /// </remarks>
        public static string WriteBaseline(string projectPath, string targetFramework, string assemblyFileName, string filter)
        {
            return WriteReport(projectPath, targetFramework, assemblyFileName, GetReport(Path.Combine(AppContext.BaseDirectory, assemblyFileName), filter));
        }

        /// <summary>
        /// Writes the baseline for an assembly from a Public API report Breakdance wrote at compile time.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        /// <param name="targetFramework">The target framework moniker, such as <c>net10.0</c>.</param>
        /// <param name="assemblyFileName">The file name of the assembly the report describes, such as <c>MyLib.dll</c>.</param>
        /// <param name="report">The report, from the generated <c>BreakdancePublicApiReports</c> class.</param>
        /// <returns>
        /// The path of the baseline that was written.
        /// </returns>
        /// <exception cref="InvalidOperationException">The report is <see langword="null"/> or empty: no report could be written at compile time.</exception>
        /// <remarks>
        /// The Breakdance generators call this for every assembly marked with <c>BreakdancePublicApi</c>. Their report is written by
        /// the compiler from the assembly's metadata, so it shows every C# feature the compiler knows, which the reflection-based
        /// <see cref="GetReport(string, string)"/> does not.
        /// </remarks>
        public static string WriteReport(string projectPath, string targetFramework, string assemblyFileName, string report)
        {
            if (string.IsNullOrWhiteSpace(report))
            {
                throw new InvalidOperationException($"No Public API report was written for '{assemblyFileName}' at compile time. " +
                    "Either the project does not reference it (the build warns with BREAK3001) or its filter selects no public type (BREAK3002).");
            }

            var baselinePath = GetBaselinePath(projectPath, targetFramework, assemblyFileName);

            Directory.CreateDirectory(Path.GetDirectoryName(baselinePath));
            File.WriteAllText(baselinePath, NormalizeLineEndings(report));
            return baselinePath;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Turns a filter value into a predicate over types.
        /// </summary>
        /// <param name="filter">The filter value; see <see cref="GetReport(string, string)"/>.</param>
        /// <returns>
        /// The predicate, or <see langword="null"/> when every type is selected.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="filter"/> contains an empty entry.</exception>
        private static Func<Type, bool> CreateTypeFilter(string filter)
        {
            if (string.Equals(filter.Trim(), AllTypesFilter, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var entries = filter.Split(',').Select(entry => entry.Trim()).ToList();
            if (entries.Any(string.IsNullOrWhiteSpace))
            {
                throw new ArgumentException($"The filter '{filter}' contains an empty entry.", nameof(filter));
            }

            // One alternation instead of a list of regexes: one match per type, and no closure or enumerator per type.
            var pattern = new Regex("^(?:" + string.Join("|", entries.Select(entry => Regex.Escape(entry).Replace(@"\*", ".*"))) + ")$", RegexOptions.CultureInvariant);
            return type => pattern.IsMatch(type.FullName);
        }

        /// <summary>
        /// Converts every line ending to <c>\n</c>, so baselines compare equal whatever platform or Git setting produced them.
        /// </summary>
        /// <param name="text">The text to normalize.</param>
        /// <returns>
        /// The text with <c>\n</c> line endings.
        /// </returns>
        private static string NormalizeLineEndings(string text) => text.Replace("\r\n", "\n").Replace("\r", "\n");

        #endregion

    }

}
