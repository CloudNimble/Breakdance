using McMaster.Extensions.CommandLineUtils;
using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Provides the entry point of the <c>dotnet breakdance</c> command-line tool, with its <c>generate</c> and <c>upgrade</c>
    /// commands. This class cannot be inherited.
    /// </summary>
    public static class Program
    {

        #region Fields

        /// <summary>
        /// Specifies the build configuration used when <c>-config</c> is not given.
        /// </summary>
        private const string DefaultConfiguration = "Debug";

        /// <summary>
        /// Specifies the help option every command accepts.
        /// </summary>
        private const string HelpOptionTemplate = "-? | -h | --help";

        #endregion

        #region Public Methods

        /// <summary>
        /// Asynchronously parses the command line and runs the requested command.
        /// </summary>
        /// <param name="args">An array that contains the command-line arguments.</param>
        /// <returns>
        /// A task object that, when awaited, produces the exit code: 0 when every step of the command succeeded.
        /// </returns>
        public static async Task<int> Main(string[] args)
        {
            var app = new CommandLineApplication
            {
                Name = "dotnet breakdance",
            };

            app.HelpOption(HelpOptionTemplate);

            app.Command("generate", command =>
            {
                command.Description = $"Generates the baselines of every Breakdance test project in a solution by running 'dotnet test {BaselineGenerationRunner.GenerateOption}' on it " +
                    $"('{BaselineGenerationRunner.GenerateProperty}' in VSTest mode).";
                var path = command.Option("-path <path>", "The solution file, or the folder that contains it. Defaults to the current directory.", CommandOptionType.SingleValue);
                var config = command.Option("-config <configuration>", $"The build configuration. Defaults to {DefaultConfiguration}.", CommandOptionType.SingleValue);

                command.HelpOption(HelpOptionTemplate);
                command.OnExecuteAsync(cancellationToken => GenerateAsync(
                    path.HasValue() ? path.Value() : Directory.GetCurrentDirectory(),
                    config.HasValue() ? config.Value() : DefaultConfiguration,
                    cancellationToken));
            });

            app.Command("upgrade", command =>
            {
                command.Description = "Applies every Breakdance code fix to the solution, removes the obsolete [BreakdanceTestAssembly] items, " +
                    $"and replaces {PackageUpgrader.LegacyPackageId} with {PackageUpgrader.AssembliesPackageId}.";
                var path = command.Option("-path <path>", "The solution file, or the folder that contains it. Defaults to the current directory.", CommandOptionType.SingleValue);

                command.HelpOption(HelpOptionTemplate);
                command.OnExecuteAsync(cancellationToken => UpgradeAsync(path.HasValue() ? path.Value() : Directory.GetCurrentDirectory(), cancellationToken));
            });

            return await app.ExecuteAsync(args).ConfigureAwait(false);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Asynchronously generates the baselines of every Breakdance test project in the solution.
        /// </summary>
        /// <param name="path">The path of the solution file, or of the folder that contains it.</param>
        /// <param name="configuration">The build configuration, such as <c>Debug</c>.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces 0 when at least one test application generated baselines and none failed;
        /// otherwise, the <c>dotnet test</c> exit code when it is not 0, or 1.
        /// </returns>
        /// <remarks>
        /// The mode comes from <see cref="TestRunnerDetector"/>. In Microsoft.Testing.Platform mode, test applications that do not
        /// use Breakdance reject <c>--breakdance-generate</c> with exit code 5 and run no tests; in VSTest mode every test runs. In
        /// both, the <c>dotnet test</c> exit code alone does not tell whether generation worked.
        /// </remarks>
        private static async Task<int> GenerateAsync(string path, string configuration, CancellationToken cancellationToken)
        {
            string solution;
            bool useTestingPlatform;
            try
            {
                solution = SolutionLocator.Find(path);
                useTestingPlatform = TestRunnerDetector.UsesTestingPlatform(Path.GetDirectoryName(solution));
            }
            catch (Exception ex) when (ex is FileNotFoundException or InvalidOperationException or JsonException)
            {
                ColorConsole.WriteError(ex.Message);
                return 1;
            }

            ColorConsole.WriteEmbeddedColorLine($"Generating baselines for [cyan]{solution}[/cyan]...", ConsoleColor.Yellow);
            if (!useTestingPlatform)
            {
                ColorConsole.WriteWarning($"'dotnet test' runs in VSTest mode here, which does not accept {BaselineGenerationRunner.GenerateOption}, so the tool uses " +
                    $"{BaselineGenerationRunner.GenerateProperty}. Breakdance projects run their tests after generating; the block in {DirectoryBuildTargetsWriter.FileName} " +
                    $"keeps other projects from running their tests. Set \"test\": {{ \"runner\": \"{TestRunnerDetector.TestingPlatformRunnerName}\" }} in global.json to generate without running tests.");
            }

            UpdateDirectoryBuildTargets(Path.GetDirectoryName(solution), useTestingPlatform);
            ColorConsole.WriteLine(string.Empty);

            var (exitCode, succeeded, failed) = await BaselineGenerationRunner.RunAsync(solution, configuration, useTestingPlatform, cancellationToken).ConfigureAwait(false);
            ColorConsole.WriteLine(string.Empty);

            foreach (var application in succeeded)
            {
                ColorConsole.WriteSuccess($"Generated: {application}");
            }

            foreach (var application in failed)
            {
                ColorConsole.WriteError($"FAILED:    {application}");
            }

            if (failed.Count > 0)
            {
                ColorConsole.WriteError($"Baseline generation FAILED for {failed.Count} test application(s).");
                return exitCode != 0 ? exitCode : 1;
            }

            if (succeeded.Count == 0)
            {
                ColorConsole.WriteError("No test application generated baselines. Check the output above for build errors, and that your test projects reference Breakdance.");
                return exitCode != 0 ? exitCode : 1;
            }

            if (exitCode != 0)
            {
                ColorConsole.WriteInfo(useTestingPlatform
                    ? $"'dotnet test' exited with code {exitCode}: test projects that do not use Breakdance reject {BaselineGenerationRunner.GenerateOption} and run no tests."
                    : $"'dotnet test' exited with code {exitCode}: check the output above for failing tests.");
            }

            ColorConsole.WriteSuccess($"Breakdance baseline generation has completed for {succeeded.Count} test application(s).");
            return 0;
        }

        /// <summary>
        /// Asynchronously moves the solution off the packages Breakdance replaced with generated code.
        /// </summary>
        /// <param name="path">The path of the solution file, or of the folder that contains it.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces 0 when the upgrade succeeded or there was nothing to upgrade; otherwise, 1.
        /// </returns>
        private static async Task<int> UpgradeAsync(string path, CancellationToken cancellationToken)
        {
            try
            {
                // Before any workspace type loads Microsoft.Build.
                MsBuildRegistration.Register();
                var solution = SolutionLocator.Find(path);
                ColorConsole.WriteEmbeddedColorLine($"Upgrading [cyan]{solution}[/cyan]...", ConsoleColor.Yellow);

                // The attribute fails the build, so it goes before the code fixes run.
                var unmarked = PackageUpgrader.RemoveTestAssemblyAttributes(solution);
                foreach (var file in unmarked)
                {
                    ColorConsole.WriteSuccess($"Removed [BreakdanceTestAssembly] from {file}");
                }

                var upgraded = await PackageUpgrader.UpgradeAsync(solution, cancellationToken).ConfigureAwait(false);
                foreach (var project in upgraded.PackageFiles)
                {
                    ColorConsole.WriteSuccess($"Replaced {PackageUpgrader.LegacyPackageId} with {PackageUpgrader.AssembliesPackageId} in {project}");
                }

                if (upgraded.PackageFiles.Count == 0 && unmarked.Count == 0 && !upgraded.ChangedCode)
                {
                    ColorConsole.WriteSuccess($"No project references {PackageUpgrader.LegacyPackageId}. Nothing to upgrade.");
                }
                else if (upgraded.PackageFiles.Count == 0 && !upgraded.ChangedCode)
                {
                    ColorConsole.WriteSuccess($"No project references {PackageUpgrader.LegacyPackageId}. Upgrade complete.");
                }
                else
                {
                    ColorConsole.WriteSuccess("Upgrade complete.");
                }

                return 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or XmlException)
            {
                ColorConsole.WriteError(ex.Message);
                return 1;
            }
        }

        /// <summary>
        /// Adds or updates the Breakdance block in the solution folder's <c>Directory.Build.targets</c> in VSTest mode, removes it
        /// in Microsoft.Testing.Platform mode, where it is not needed, and reports what changed.
        /// </summary>
        /// <param name="solutionFolder">The folder that contains the solution.</param>
        /// <param name="useTestingPlatform"><see langword="true"/> if <c>dotnet test</c> runs in Microsoft.Testing.Platform mode, so the block is removed; <see langword="false"/> if it runs in VSTest mode, so the block is written.</param>
        /// <remarks>
        /// The block only saves time, so a file that cannot be read or written is reported as a warning and generation goes on.
        /// </remarks>
        private static void UpdateDirectoryBuildTargets(string solutionFolder, bool useTestingPlatform)
        {
            var path = Path.Combine(solutionFolder, DirectoryBuildTargetsWriter.FileName);
            try
            {
                var change = useTestingPlatform ? DirectoryBuildTargetsWriter.Remove(solutionFolder) : DirectoryBuildTargetsWriter.Write(solutionFolder);
                var message = change switch
                {
                    DirectoryBuildTargetsChange.Created => $"Created {path}, so test projects that do not use Breakdance skip baseline generation in VSTest mode.",
                    DirectoryBuildTargetsChange.Updated => $"Updated the Breakdance block in {path}.",
                    DirectoryBuildTargetsChange.Removed => $"Removed the Breakdance block from {path}: Microsoft.Testing.Platform mode does not need it.",
                    DirectoryBuildTargetsChange.Deleted => $"Deleted {path}, which held only the Breakdance block: Microsoft.Testing.Platform mode does not need it.",
                    _ => null,
                };

                if (message is not null)
                {
                    ColorConsole.WriteInfo(message);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException or InvalidOperationException)
            {
                ColorConsole.WriteWarning(useTestingPlatform
                    ? $"Could not remove the Breakdance block from {path}: {ex.Message} Generation continues."
                    : $"Could not update {path}: {ex.Message} Generation continues; every test in the solution runs.");
            }
        }

        #endregion

    }

}
