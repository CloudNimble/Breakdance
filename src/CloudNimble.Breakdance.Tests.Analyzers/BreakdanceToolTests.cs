using System.IO;
using System.Linq;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tools;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Runs the built <c>dotnet breakdance generate</c> tool against real Microsoft.Testing.Platform solutions.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BreakdanceToolTests
    {

        #region Fields

        /// <summary>
        /// The folder of the test project that does not use Breakdance.
        /// </summary>
        private const string PlainProjectName = "Plain";

        /// <summary>
        /// The packages of an MSTest project on Microsoft.Testing.Platform.
        /// </summary>
        private const string TestingPlatformPackages = """<PackageReference Include="MSTest" Version="4.*" />""";

        /// <summary>
        /// The packages of an MSTest project on VSTest.
        /// </summary>
        private const string VSTestPackages = """
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.*" />
            <PackageReference Include="MSTest.TestAdapter" Version="4.*" />
            <PackageReference Include="MSTest.TestFramework" Version="4.*" />
            """;

        /// <summary>
        /// The body of a baseline method that succeeds by writing <c>Generated.txt</c> in the project folder.
        /// </summary>
        private const string WriteGeneratedBody = "File.WriteAllText(Path.Combine(projectPath, \"Generated.txt\"), \"generated\")";

        private BreakdanceTestProject _testProject = null!;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the built tool, which the test project's reference to it builds.
        /// </summary>
        private static string ToolPath => Path.Combine(BreakdanceTestProject.SourceRoot, "CloudNimble.Breakdance.Tools", "bin", BreakdanceTestProject.Configuration, "net10.0", "Breakdance.Tools.dll");

        #endregion

        #region Public Methods

        [TestInitialize]
        public void TestInitialize()
        {
            _testProject = new BreakdanceTestProject();
        }

        [TestCleanup]
        public void TestCleanup()
        {
            _testProject.Dispose();
        }

        [TestMethod]
        public void Generate_GeneratesTheBreakdanceProjectsBaselinesAndRunsNoTests()
        {
            WriteSolution(includeBreakdanceProject: true, WriteGeneratedBody);

            var (exitCode, output) = RunTool(_testProject.Directory);

            exitCode.Should().Be(0, output);
            output.Should().Contain("[Breakdance] OK   Generators.Write", "the tool streams the generator output")
                .And.Contain("Generated: Consumer (net10.0)")
                .And.Contain("completed for 1 test application(s).");
            File.ReadAllText(Path.Combine(_testProject.Directory, "Generated.txt")).Should().Be("generated");
            File.Exists(MarkerPath("Consumer")).Should().BeFalse("the Breakdance project generates instead of running its tests");
            File.Exists(MarkerPath(PlainProjectName)).Should().BeFalse("a project that does not use Breakdance rejects the option and runs no tests");
        }

        [TestMethod]
        public void Generate_InTestingPlatformMode_RemovesTheDirectoryBuildTargetsBlock()
        {
            WriteSolution(includeBreakdanceProject: true, WriteGeneratedBody);
            DirectoryBuildTargetsWriter.Write(_testProject.Directory);

            var (exitCode, output) = RunTool(_testProject.Directory);

            exitCode.Should().Be(0, output);
            output.Should().Contain("Microsoft.Testing.Platform mode does not need it");
            File.Exists(Path.Combine(_testProject.Directory, DirectoryBuildTargetsWriter.FileName)).Should().BeFalse("the file held only the block");
        }

        [TestMethod]
        public void Generate_WhenABaselineMethodFails_ReturnsNonZero()
        {
            WriteSolution(includeBreakdanceProject: true, "throw new System.InvalidOperationException(\"generator failure\")");

            var (exitCode, output) = RunTool(_testProject.Directory);

            exitCode.Should().NotBe(0, output);
            output.Should().Contain("[Breakdance] FAIL Generators.Write")
                .And.Contain("FAILED:    Consumer (net10.0)")
                .And.Contain("Baseline generation FAILED for 1 test application(s).", "the application is counted once though dotnet test repeats its output");
        }

        [TestMethod]
        public void Generate_InVSTestMode_GeneratesWithTheMSBuildPropertyAndSkipsProjectsWithoutBreakdance()
        {
            WriteSolution(includeBreakdanceProject: true, WriteGeneratedBody, useTestingPlatform: false);

            var (exitCode, output) = RunTool(_testProject.Directory);

            exitCode.Should().Be(0, output);
            output.Should().Contain("runs in VSTest mode here").And.Contain("Generated: Consumer (net10.0)");
            File.ReadAllText(Path.Combine(_testProject.Directory, "Generated.txt")).Should().Be("generated");
            File.Exists(MarkerPath("Consumer")).Should().BeTrue("a VSTest Breakdance project runs its tests after generating");
            File.Exists(MarkerPath(PlainProjectName)).Should().BeFalse("the Directory.Build.targets block keeps a project without Breakdance from running its tests");
        }

        [TestMethod]
        public void Generate_InVSTestMode_WithoutTheDirectoryBuildTargetsBlock_RunsEveryTest()
        {
            WriteSolution(includeBreakdanceProject: true, WriteGeneratedBody, useTestingPlatform: false);

            var (exitCode, output) = _testProject.RunDotNet($"test Tests.slnx -c {BreakdanceTestProject.Configuration} -p:BreakdanceGenerate=true");

            exitCode.Should().Be(0, output);
            File.Exists(MarkerPath(PlainProjectName)).Should().BeTrue("without the block, VSTest mode runs every test in the solution; this proves the block is what skips it");
        }

        [TestMethod]
        public void Generate_WithNoBreakdanceProject_RunsNoTestsAndReturnsNonZero()
        {
            WriteSolution(includeBreakdanceProject: false, string.Empty);

            var (exitCode, output) = RunTool(_testProject.Directory);

            exitCode.Should().NotBe(0, output);
            output.Should().Contain("No test application generated baselines.");
            File.Exists(MarkerPath(PlainProjectName)).Should().BeFalse("a project that does not use Breakdance rejects the option and runs no tests");
        }

        [TestMethod]
        public void Generate_WithASolutionFilePath_UsesThatSolution()
        {
            WriteSolution(includeBreakdanceProject: true, WriteGeneratedBody);
            File.Copy(Path.Combine(_testProject.Directory, "Tests.slnx"), Path.Combine(_testProject.Directory, "Other.slnx"));

            var (exitCode, output) = RunTool(Path.Combine(_testProject.Directory, "Tests.slnx"));

            exitCode.Should().Be(0, output);
            File.Exists(Path.Combine(_testProject.Directory, "Generated.txt")).Should().BeTrue(output);
        }

        [TestMethod]
        public void Generate_WithTwoSolutionsInTheFolder_ReturnsOne()
        {
            File.WriteAllText(Path.Combine(_testProject.Directory, "A.slnx"), "<Solution />");
            File.WriteAllText(Path.Combine(_testProject.Directory, "B.sln"), string.Empty);

            var (exitCode, output) = RunTool(_testProject.Directory);

            exitCode.Should().Be(1, output);
            output.Should().Contain("contains more than one solution file (A.slnx, B.sln)");
        }

        [TestMethod]
        public void Generate_WithNoSolution_ReturnsOne()
        {
            var (exitCode, output) = RunTool(_testProject.Directory);

            exitCode.Should().Be(1, output);
            output.Should().Contain("No solution file was found");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Builds a test class with one test that leaves a marker file when it runs, and optionally one baseline method.
        /// </summary>
        /// <param name="projectName">The project name, used as the namespace and the marker file name.</param>
        /// <param name="baselineBody">The baseline method's body, which can use <c>projectPath</c>; <see langword="null"/> for none.</param>
        /// <returns>The C# source.</returns>
        private string GetSource(string projectName, string baselineBody)
        {
            var baselineMethod = baselineBody is null
                ? string.Empty
                : $$"""
                    [CloudNimble.Breakdance.Assemblies.BreakdanceBaseline]
                    public static void Write(string projectPath) => {{baselineBody}};
                """;

            return $$"""
                using System.IO;
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                namespace {{projectName}}
                {
                    [TestClass]
                    public class Generators
                    {
                {{baselineMethod}}

                        [TestMethod]
                        public void LeavesAMarker() => File.WriteAllText(@"{{MarkerPath(projectName)}}", "ran");
                    }
                }
                """;
        }

        /// <summary>
        /// Gets the file a project's test writes when it runs.
        /// </summary>
        /// <param name="projectName">The project name.</param>
        /// <returns>The marker file path.</returns>
        private string MarkerPath(string projectName) => Path.Combine(_testProject.Directory, $"{projectName}.ran");

        /// <summary>
        /// Runs <c>dotnet breakdance generate</c>.
        /// </summary>
        /// <param name="path">The <c>-path</c> value.</param>
        /// <returns>The tool's exit code and output.</returns>
        private (int ExitCode, string Output) RunTool(string path) =>
            _testProject.RunDotNet($"\"{ToolPath}\" generate -path \"{path}\" -config {BreakdanceTestProject.Configuration}");

        /// <summary>
        /// Writes a solution with an MSTest project that does not use Breakdance and, optionally, one that does, plus a
        /// <c>global.json</c> that selects the <c>dotnet test</c> mode.
        /// </summary>
        /// <param name="includeBreakdanceProject">Whether to add the Breakdance test project.</param>
        /// <param name="baselineBody">The Breakdance project's baseline method body.</param>
        /// <param name="useTestingPlatform">Whether the projects and <c>dotnet test</c> use Microsoft.Testing.Platform rather than VSTest.</param>
        private void WriteSolution(bool includeBreakdanceProject, string baselineBody, bool useTestingPlatform = true)
        {
            var runner = useTestingPlatform ? TestRunnerDetector.TestingPlatformRunnerName : TestRunnerDetector.VSTestRunnerName;
            File.WriteAllText(Path.Combine(_testProject.Directory, "global.json"), $$"""
                {
                    "test": {
                        "runner": "{{runner}}"
                    }
                }
                """);

            var testProperties = useTestingPlatform ? "<OutputType>Exe</OutputType><EnableMSTestRunner>true</EnableMSTestRunner>" : string.Empty;
            var testPackages = useTestingPlatform ? TestingPlatformPackages : VSTestPackages;

            var plainDirectory = Path.Combine(_testProject.Directory, PlainProjectName);
            Directory.CreateDirectory(plainDirectory);
            File.WriteAllText(Path.Combine(plainDirectory, "Tests.cs"), GetSource(PlainProjectName, null));
            File.WriteAllText(Path.Combine(plainDirectory, $"{PlainProjectName}.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                    <PropertyGroup>
                        <TargetFramework>net10.0</TargetFramework>
                        {testProperties}
                    </PropertyGroup>
                    <ItemGroup>
                        {testPackages}
                    </ItemGroup>
                </Project>
                """);

            var projects = $"""<Project Path="{PlainProjectName}/{PlainProjectName}.csproj" />""";
            if (includeBreakdanceProject)
            {
                _testProject.WriteSdkProject($"<TargetFramework>net10.0</TargetFramework>{testProperties}", GetSource("Consumer", baselineBody), $"""
                    <Compile Remove="{PlainProjectName}/**" />
                    <None Remove="{PlainProjectName}/**" />
                    {testPackages}
                    {(useTestingPlatform ? string.Empty : BreakdanceTestProject.TestingPlatformReference)}
                    """);
                projects += """<Project Path="Consumer.csproj" />""";
            }
            else
            {
                _testProject.WriteNuGetConfig();
            }

            File.WriteAllText(Path.Combine(_testProject.Directory, "Tests.slnx"), $"<Solution>{projects}</Solution>");
        }

        #endregion

    }

}
