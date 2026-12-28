using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Assemblies;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// A temporary project that imports Breakdance.Assemblies' <c>buildTransitive</c> props and targets straight from this
    /// repository, the way a NuGet package consumer receives them.
    /// </summary>
    /// <remarks>
    /// The project lives under the system temp folder, outside the repository, so the repository's <c>Directory.Build.props</c>
    /// and <c>global.json</c> do not apply to it.
    /// </remarks>
    internal sealed class BreakdanceTestProject : IDisposable
    {

        #region Fields

        /// <summary>
        /// The longest a <c>dotnet</c> command may run before the test fails.
        /// </summary>
        private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(5);

        /// <summary>
        /// <see langword="true"/> after a successful build of this project, so a later build can skip restore.
        /// </summary>
        private bool _buildRestored;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the build configuration of this test run (<c>Debug</c> or <c>Release</c>), read from the output folder layout.
        /// </summary>
        public static string Configuration => new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).Parent!.Name;

        /// <summary>
        /// Gets the folder that holds the temporary project.
        /// </summary>
        public string Directory { get; }

        /// <summary>
        /// Gets the repository's <c>src</c> folder.
        /// </summary>
        public static string SourceRoot => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

        /// <summary>
        /// Gets the Microsoft.Testing.Platform reference a VSTest project that references the Breakdance DLL directly needs: the
        /// dependency the package would bring, at the version Breakdance was built against, with its build assets excluded as
        /// in the package. An MTP project must not use this reference: excluding those assets also drops the
        /// <c>ComputeRunArguments</c> target that passes <c>TestingPlatformCommandLineArguments</c> to <c>dotnet test</c>.
        /// </summary>
        public static string TestingPlatformReference
        {
            get
            {
                var version = typeof(Assemblies.PublicApiBaselineHelpers).Assembly.GetReferencedAssemblies()
                    .Single(assembly => assembly.Name == "Microsoft.Testing.Platform").Version!;

                return $"""<PackageReference Include="Microsoft.Testing.Platform" Version="{version.ToString(3)}" ExcludeAssets="build;buildTransitive;buildMultiTargeting" />""";
            }
        }

        /// <summary>
        /// Gets the folder that holds Breakdance.Assemblies' <c>buildTransitive</c> props and targets.
        /// </summary>
        private static string BuildTransitivePath => Path.Combine(SourceRoot, "CloudNimble.Breakdance.Assemblies", "buildTransitive");

        #endregion

        #region Constructors

        /// <summary>
        /// Creates an empty project folder under the system temp folder.
        /// </summary>
        public BreakdanceTestProject()
        {
            Directory = Path.Combine(Path.GetTempPath(), $"bd_{Guid.NewGuid():N}");
            System.IO.Directory.CreateDirectory(Directory);
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Builds the project in this test run's configuration.
        /// </summary>
        /// <returns>The exit code and the combined standard output and error.</returns>
        public (int ExitCode, string Output) Build()
        {
            var noRestore = _buildRestored ? " --no-restore" : string.Empty;
            var result = RunDotNet($"build -c {Configuration} -nologo{noRestore}");
            if (result.ExitCode == 0)
            {
                _buildRestored = true;
            }

            return result;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (System.IO.Directory.Exists(Directory))
            {
                System.IO.Directory.Delete(Directory, true);
            }
        }

        /// <summary>
        /// Gets a path in one of the project's output directories.
        /// </summary>
        /// <param name="targetFramework">The target framework whose output directory to use.</param>
        /// <param name="relativePath">The path relative to the output directory.</param>
        /// <returns>The path relative to the project folder.</returns>
        public static string OutputPath(string targetFramework, string relativePath) => Path.Combine("bin", Configuration, targetFramework, relativePath);

        /// <summary>
        /// Runs a program in the project folder.
        /// </summary>
        /// <param name="fileName">The program, such as <c>dotnet</c> or a .NET Framework test application.</param>
        /// <param name="arguments">The arguments, already quoted where needed.</param>
        /// <returns>The exit code and the combined standard output and error.</returns>
        public (int ExitCode, string Output) Run(string fileName, string arguments)
        {
            var startInfo = new ProcessStartInfo(fileName, arguments)
            {
                WorkingDirectory = Directory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

            // MSBuildLocator points this process at the SDK's MSBuild through MSBUILD* variables; a child dotnet must pick its
            // own. Build servers are turned off so no process keeps the temporary folder open after the test.
            foreach (var key in startInfo.Environment.Keys.Where(key => key.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                startInfo.Environment.Remove(key);
            }

            // On GitHub Actions, a test framework that sees GITHUB_STEP_SUMMARY writes its results to the job summary. Some
            // temporary test projects fail on purpose, and their results must not appear there as the job's own.
            startInfo.Environment.Remove("GITHUB_STEP_SUMMARY");

            // TUnit also copies each run's report to a folder every test process in the job shares, and the next TUnit run
            // merges whatever it finds there into its own summary. Removing GITHUB_STEP_SUMMARY does not stop that copy.
            startInfo.Environment["TUNIT_AGGREGATE_REPORTS"] = "off";
            startInfo.Environment["TUNIT_DISABLE_GITHUB_REPORTER"] = "true";
            startInfo.Environment["TUNIT_DISABLE_HTML_REPORTER"] = "true";

            startInfo.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "false";
            startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
            startInfo.Environment["UseSharedCompilation"] = "true";

            using var process = new Process { StartInfo = startInfo };
            process.Start();
            // Read both streams concurrently. Standard output and standard error arrive on different
            // threads, so they cannot share one unsynchronized buffer.
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(CommandTimeout))
            {
                process.Kill(true);
                process.WaitForExit();
                throw new TimeoutException($"'{fileName} {arguments}' did not finish within {CommandTimeout}.{Environment.NewLine}{ReadOutput(stdoutTask, stderrTask)}");
            }

            process.WaitForExit();
            return (process.ExitCode, ReadOutput(stdoutTask, stderrTask));
        }

        /// <summary>
        /// Runs <c>dotnet</c> in the project folder.
        /// </summary>
        /// <param name="arguments">The arguments, already quoted where needed.</param>
        /// <returns>The exit code and the combined standard output and error.</returns>
        public (int ExitCode, string Output) RunDotNet(string arguments) => Run("dotnet", arguments);

        /// <summary>
        /// Runs <c>dotnet test</c> with baseline generation, so wrapper tests execute through the test framework.
        /// </summary>
        /// <param name="targetFramework">The target framework moniker.</param>
        /// <param name="noBuild">Whether to pass <c>--no-build</c>, after the project has already been built.</param>
        /// <param name="useTestingPlatform">
        /// <see langword="true"/> to opt the temporary project into the Microsoft.Testing.Platform <c>dotnet test</c> mode
        /// (a <c>global.json</c> test runner). VSTest's console logger is rejected in that mode.
        /// </param>
        /// <param name="extraArguments">
        /// Extra arguments passed to the test host. The default is MSTest's filter for wrapper tests. TUnit callers pass
        /// the treenode filter and the reflection option instead; MSTest rejects those (exit 5).
        /// </param>
        /// <returns>The exit code and the combined standard output and error.</returns>
        public (int ExitCode, string Output) GenerateViaTest(string targetFramework, bool noBuild = true, bool useTestingPlatform = false, string extraArguments = null)
        {
            var noBuildArgument = noBuild ? " --no-build" : string.Empty;
            if (useTestingPlatform)
            {
                File.WriteAllText(Path.Combine(Directory, "global.json"), """
                    {
                      "test": {
                        "runner": "Microsoft.Testing.Platform"
                      }
                    }
                    """);
                extraArguments ??= $"--filter FullyQualifiedName~{BreakdanceGenerate.MethodPrefix}";
                // --no-build does not re-evaluate TestingPlatformCommandLineArguments, so the generate option and
                // filter have to be on the command line.
                return RunDotNet($"test{noBuildArgument} -c {Configuration} -p:BreakdanceGenerate=true --framework {targetFramework} --breakdance-generate {extraArguments}");
            }

            return RunDotNet($"test{noBuildArgument} -c {Configuration} -p:BreakdanceGenerate=true --framework {targetFramework} --logger \"console;verbosity=detailed\"");
        }

        /// <summary>
        /// Writes a <c>nuget.config</c> that restores from nuget.org only, so the machine's other feeds play no part.
        /// </summary>
        public void WriteNuGetConfig() =>
            File.WriteAllText(Path.Combine(Directory, "nuget.config"), """
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                    <packageSources>
                        <clear />
                        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                    </packageSources>
                </configuration>
                """);

        /// <summary>
        /// Writes a project with no SDK that imports only the Breakdance props and targets, for evaluation with the MSBuild API.
        /// </summary>
        /// <param name="propertyXml">Property elements to set between the props and targets imports.</param>
        /// <param name="itemXml">Item elements to add between the props and targets imports.</param>
        /// <returns>The project file path.</returns>
        public string WriteEvaluationProject(string propertyXml, string itemXml = "")
        {
            var projectFile = Path.Combine(Directory, "Evaluation.proj");
            File.WriteAllText(projectFile, $"""
                <Project>
                    <Import Project="{Path.Combine(BuildTransitivePath, "Breakdance.Assemblies.props")}" />
                    <PropertyGroup>
                        {propertyXml}
                    </PropertyGroup>
                    <ItemGroup>
                        {itemXml}
                    </ItemGroup>
                    <Import Project="{Path.Combine(BuildTransitivePath, "Breakdance.Assemblies.targets")}" />
                </Project>
                """);

            return projectFile;
        }

        /// <summary>
        /// Writes a buildable VSTest-style test project that imports the Breakdance props and targets and uses the Breakdance
        /// source generator built from this repository.
        /// </summary>
        /// <param name="propertyXml">Property elements to set in the project, such as <c>TargetFrameworks</c>.</param>
        /// <param name="source">The C# source of the project's single code file.</param>
        /// <param name="itemXml">Item elements to add, such as test framework <c>PackageReference</c> items.</param>
        /// <param name="assembliesTargetFramework">
        /// The Breakdance.Assemblies build to reference: by default the one for the project's own target framework. A project that
        /// targets a framework Breakdance.Assemblies does not build, such as <c>net8.0</c>, references <c>netstandard2.0</c>, as
        /// NuGet would choose.
        /// </param>
        /// <returns>The project file path.</returns>
        /// <remarks>
        /// <c>IsTestProject</c> is set, so without a test framework the build integration takes over the entry point and the
        /// project needs no package restore beyond the targeting packs. <c>OutputType</c> is <c>Exe</c> at evaluation, as
        /// Microsoft.NET.Test.Sdk sets it in real VSTest projects, so the build writes the runtimeconfig.json the host needs.
        /// </remarks>
        public string WriteSdkProject(string propertyXml, string source, string itemXml = "", string assembliesTargetFramework = "$(TargetFramework)")
        {
            var assembliesOutput = Path.Combine(SourceRoot, "CloudNimble.Breakdance.Assemblies", "bin", Configuration);
            var analyzerPath = Path.Combine(AppContext.BaseDirectory, "CloudNimble.Breakdance.Analyzers.dll");

            _buildRestored = false;
            WriteNuGetConfig();
            File.WriteAllText(Path.Combine(Directory, "Generators.cs"), source);

            var projectFile = Path.Combine(Directory, "Consumer.csproj");
            File.WriteAllText(projectFile, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                    <Import Project="{Path.Combine(BuildTransitivePath, "Breakdance.Assemblies.props")}" />
                    <PropertyGroup>
                        <IsTestProject>true</IsTestProject>
                        <OutputType>Exe</OutputType>
                        <LangVersion>latest</LangVersion>
                        {propertyXml}
                    </PropertyGroup>
                    <ItemGroup>
                        <Reference Include="CloudNimble.Breakdance.Assemblies">
                            <HintPath>{assembliesOutput}{Path.DirectorySeparatorChar}{assembliesTargetFramework}{Path.DirectorySeparatorChar}CloudNimble.Breakdance.Assemblies.dll</HintPath>
                        </Reference>
                        <Analyzer Include="{analyzerPath}" />
                        {itemXml}
                    </ItemGroup>
                    <Import Project="{Path.Combine(BuildTransitivePath, "Breakdance.Assemblies.targets")}" />
                </Project>
                """);

            return projectFile;
        }

        /// <summary>
        /// Writes a class library in a subfolder of the project folder, for the test project to reference.
        /// </summary>
        /// <param name="name">The library's project and assembly name, which is also its folder name.</param>
        /// <param name="source">The C# source of the library's single code file.</param>
        /// <param name="targetFramework">The library's target framework; <c>netstandard2.0</c> for .NET Framework test projects.</param>
        /// <returns>The library's project file path, relative to the project folder.</returns>
        /// <remarks>The test project must remove the folder from its own default items: <c>&lt;Compile Remove="name/**" /&gt;</c>.</remarks>
        public string WriteLibraryProject(string name, string source, string targetFramework = "net10.0")
        {
            _buildRestored = false;
            var libraryDirectory = Path.Combine(Directory, name);
            System.IO.Directory.CreateDirectory(libraryDirectory);

            File.WriteAllText(Path.Combine(libraryDirectory, $"{name}.cs"), source);
            File.WriteAllText(Path.Combine(libraryDirectory, $"{name}.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                    <PropertyGroup>
                        <TargetFramework>{targetFramework}</TargetFramework>
                    </PropertyGroup>
                </Project>
                """);

            return Path.Combine(name, $"{name}.csproj");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Combines the completed standard-output and standard-error reads of a finished process.
        /// </summary>
        /// <param name="stdoutTask">The standard-output read.</param>
        /// <param name="stderrTask">The standard-error read.</param>
        /// <returns>Standard output followed by standard error.</returns>
        private static string ReadOutput(Task<string> stdoutTask, Task<string> stderrTask) =>
            stdoutTask.GetAwaiter().GetResult() + stderrTask.GetAwaiter().GetResult();

        #endregion

    }

}
