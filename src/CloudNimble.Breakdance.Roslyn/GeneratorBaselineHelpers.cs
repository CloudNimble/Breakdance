using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudNimble.Breakdance.Assemblies;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// Provides methods that write a source generator's output to baseline files, one folder per generator, and compare later runs
    /// with them. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// A baseline method writes the files when you run <c>dotnet breakdance generate</c>, and a test compares every later run:
    /// <code>
    /// [TestClass]
    /// public class NamesGeneratorTests : BreakdanceRoslynTestBase
    /// {
    ///     private const string Source = "class A { } class B { }";
    ///
    ///     [BreakdanceBaseline]
    ///     public void WriteNamesBaseline(string projectPath) =>
    ///         GeneratorBaselineHelpers.WriteBaseline(projectPath, "TwoClasses", RunGenerator(new NamesGenerator(), Source));
    ///
    ///     [TestMethod]
    ///     public void NamesGenerator_MatchesItsBaseline() =>
    ///         GeneratorBaselineHelpers.VerifyBaseline("TwoClasses", RunGenerator(new NamesGenerator(), Source));
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// <para>
    /// Each generated file is written to <c>Baselines/Generators/&lt;name&gt;/&lt;generator type&gt;/&lt;hint name&gt;.txt</c>. The
    /// <c>.txt</c> keeps the build from compiling the baselines as code, and the Breakdance build integration copies the
    /// <c>Baselines</c> folder next to the test assembly, where <see cref="VerifyBaseline"/> reads it. Lines end with <c>\n</c>
    /// on every platform.
    /// </para>
    /// <para>
    /// A run with several generators gets one folder per generator, so each one's output is compared on its own (roslyn-sdk
    /// #1087). Pass <c>generator</c> to write or compare only one of them.
    /// </para>
    /// </remarks>
    public static class GeneratorBaselineHelpers
    {

        #region Fields

        /// <summary>
        /// Specifies the folder, inside <see cref="PublicApiBaselineHelpers.BaselinesFolderName"/>, that holds generator baselines.
        /// </summary>
        public const string GeneratorsFolderName = "Generators";

        /// <summary>
        /// Specifies the extension added to each generated file's hint name, so the build does not compile the baseline.
        /// </summary>
        private const string BaselineExtension = ".txt";

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets the folder that holds the baselines of one named run.
        /// </summary>
        /// <param name="rootPath">The test project directory, or the test output directory.</param>
        /// <param name="name">The name the run's baselines are kept under, such as <c>TwoClasses</c>.</param>
        /// <returns>
        /// The path <c>&lt;rootPath&gt;/Baselines/Generators/&lt;name&gt;</c>.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="rootPath"/> or <paramref name="name"/> is <see langword="null"/>, empty, or whitespace.
        /// </exception>
        public static string GetBaselineFolder(string rootPath, string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            return Path.Combine(rootPath, PublicApiBaselineHelpers.BaselinesFolderName, GeneratorsFolderName, name);
        }

        /// <summary>
        /// Compares what a generator run produced with the baselines kept under <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name the baselines were written under.</param>
        /// <param name="result">The result of the run, from <see cref="BreakdanceRoslynTestBase.RunGenerator"/>.</param>
        /// <param name="generator">The type of the one generator whose output is compared, or <see langword="null"/> to compare every generator in the run.</param>
        /// <param name="rootPath">The directory that contains the <c>Baselines</c> folder, or <see langword="null"/> to use the test output directory.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="result"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="generator"/> is not part of the run.
        /// -or-
        /// <paramref name="name"/> is <see langword="null"/>, empty, or whitespace.
        /// </exception>
        /// <exception cref="DirectoryNotFoundException">
        /// No baselines were written under <paramref name="name"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// A file is missing, new, or different from its baseline. The message lists every difference.
        /// </exception>
        public static void VerifyBaseline(string name, GeneratorDriverRunResult result, Type generator = null, string rootPath = null)
        {
            ArgumentNullException.ThrowIfNull(result);

            // The run is checked first, so a generator that did not run is reported as that, not as a missing baseline.
            var actual = GetFiles(result, generator);
            var folder = GetBaselineFolder(rootPath ?? AppContext.BaseDirectory, name);
            var expected = ReadFolder(folder, generator);
            if (expected is null)
            {
                throw new DirectoryNotFoundException($"No generator baseline is kept under '{name}' at '{folder}'. Generate it with 'dotnet breakdance generate'.");
            }

            var differences = expected.Keys.Except(actual.Keys, StringComparer.Ordinal).Select(path => $"- {path}: in the baseline, but no longer generated")
                .Concat(actual.Keys.Except(expected.Keys, StringComparer.Ordinal).Select(path => $"- {path}: generated, but not in the baseline"))
                .Concat(actual.Keys.Intersect(expected.Keys, StringComparer.Ordinal).Select(path => DescribeDifference(path, expected[path], actual[path])).Where(difference => difference is not null))
                .OrderBy(difference => difference, StringComparer.Ordinal)
                .ToList();

            if (differences.Count > 0)
            {
                throw new InvalidOperationException(
                    $"The generator output no longer matches its baseline '{name}' in '{folder}':{Environment.NewLine}{string.Join(Environment.NewLine, differences)}{Environment.NewLine}" +
                    "If the change is intended, run 'dotnet breakdance generate' and review the baseline diff.");
            }
        }

        /// <summary>
        /// Writes what a generator run produced as the baselines kept under <paramref name="name"/>, replacing any written before.
        /// </summary>
        /// <param name="projectPath">The test project directory, which a <c>[BreakdanceBaseline]</c> method receives.</param>
        /// <param name="name">The name to keep the baselines under, such as <c>TwoClasses</c>.</param>
        /// <param name="result">The result of the run, from <see cref="BreakdanceRoslynTestBase.RunGenerator"/>.</param>
        /// <param name="generator">The type of the one generator whose output is written, or <see langword="null"/> to write every generator in the run.</param>
        /// <returns>
        /// The folder the baselines were written to.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="result"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="generator"/> is not part of the run.
        /// -or-
        /// <paramref name="projectPath"/> or <paramref name="name"/> is <see langword="null"/>, empty, or whitespace.
        /// </exception>
        /// <remarks>
        /// The generator folders being written are deleted first, so a file the generator no longer produces does not linger. Other
        /// generators' folders under the same name are left alone.
        /// </remarks>
        public static string WriteBaseline(string projectPath, string name, GeneratorDriverRunResult result, Type generator = null)
        {
            ArgumentNullException.ThrowIfNull(result);

            var folder = GetBaselineFolder(projectPath, name);
            foreach (var run in SelectRuns(result, generator))
            {
                var generatorFolder = Path.Combine(folder, run.Generator.GetGeneratorType().Name);
                if (Directory.Exists(generatorFolder))
                {
                    Directory.Delete(generatorFolder, recursive: true);
                }

                Directory.CreateDirectory(generatorFolder);
            }

            foreach (var (path, text) in GetFiles(result, generator))
            {
                var file = Path.Combine(folder, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, text);
            }

            return folder;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Describes the first line where a generated file differs from its baseline.
        /// </summary>
        /// <param name="path">The path of the file in the baseline folder.</param>
        /// <param name="expected">The text of the baseline.</param>
        /// <param name="actual">The generated text.</param>
        /// <returns>
        /// A line that names the file and shows the first differing line before and after, or <see langword="null"/> when the texts are equal.
        /// </returns>
        private static string DescribeDifference(string path, string expected, string actual)
        {
            if (expected == actual)
            {
                return null;
            }

            var expectedLines = expected.Split('\n');
            var actualLines = actual.Split('\n');
            var line = 0;
            while (line < expectedLines.Length && line < actualLines.Length && expectedLines[line] == actualLines[line])
            {
                line++;
            }

            return $"- {path}: line {line + 1} was '{(line < expectedLines.Length ? expectedLines[line] : "(end of file)")}', " +
                $"now '{(line < actualLines.Length ? actualLines[line] : "(end of file)")}'";
        }

        /// <summary>
        /// Gets the generated files of a run, keyed by their path in the baseline folder.
        /// </summary>
        /// <param name="result">The result of the run.</param>
        /// <param name="generator">The type of the one generator whose output is read, or <see langword="null"/> for every generator.</param>
        /// <returns>
        /// A dictionary of each file's text, with <c>\n</c> line endings, keyed by its <c>&lt;generator type&gt;/&lt;hint name&gt;.txt</c> path.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="generator"/> is not part of the run.
        /// </exception>
        private static Dictionary<string, string> GetFiles(GeneratorDriverRunResult result, Type generator)
        {
            return SelectRuns(result, generator)
                .SelectMany(run => run.GeneratedSources.Select(generated => (
                    Path: $"{run.Generator.GetGeneratorType().Name}/{generated.HintName.Replace('\\', '/')}{BaselineExtension}",
                    Text: NormalizeLineEndings(generated.SourceText.ToString()))))
                .ToDictionary(file => file.Path, file => file.Text, StringComparer.Ordinal);
        }

        /// <summary>
        /// Converts every line ending to <c>\n</c>, so baselines compare equal whatever platform or Git setting produced them.
        /// </summary>
        /// <param name="text">The text to normalize.</param>
        /// <returns>
        /// The text with every CRLF and CR replaced by LF.
        /// </returns>
        private static string NormalizeLineEndings(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

        /// <summary>
        /// Reads the baseline files under a folder, keyed the same way as <see cref="GetFiles"/>.
        /// </summary>
        /// <param name="folder">The baseline folder of one named run.</param>
        /// <param name="generator">The type of the one generator whose folder is read, or <see langword="null"/> for every generator.</param>
        /// <returns>
        /// A dictionary of each file's text keyed by its relative path, or <see langword="null"/> when the folder, or the generator's folder, does not exist.
        /// </returns>
        private static Dictionary<string, string> ReadFolder(string folder, Type generator)
        {
            var searched = generator is null ? folder : Path.Combine(folder, generator.Name);
            if (!Directory.Exists(searched))
            {
                return null;
            }

            return Directory.EnumerateFiles(searched, "*" + BaselineExtension, SearchOption.AllDirectories)
                .ToDictionary(
                    file => Path.GetRelativePath(folder, file).Replace('\\', '/'),
                    file => NormalizeLineEndings(File.ReadAllText(file)),
                    StringComparer.Ordinal);
        }

        /// <summary>
        /// Selects the runs of a result to write or compare.
        /// </summary>
        /// <param name="result">The result of the run.</param>
        /// <param name="generator">The type of the one generator to select, or <see langword="null"/> to select every run.</param>
        /// <returns>
        /// The selected generator runs.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="generator"/> did not run.
        /// </exception>
        private static IEnumerable<GeneratorRunResult> SelectRuns(GeneratorDriverRunResult result, Type generator)
        {
            if (generator is null)
            {
                return result.Results;
            }

            var runs = result.Results.Where(run => run.Generator.GetGeneratorType() == generator).ToList();
            return runs.Count > 0
                ? runs
                : throw new ArgumentException($"The generator '{generator.Name}' is not part of this run.", nameof(generator));
        }

        #endregion

    }

}
