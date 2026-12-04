using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Builds real multi-targeted projects with the Breakdance source generator and runs each target framework with
    /// <c>--breakdance-generate</c>, to verify which generators run where.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BreakdanceBaselineGeneratorTests
    {

        #region Fields

        /// <summary>
        /// Generators that write <c>Baselines/&lt;kind&gt;/&lt;tfm&gt;.txt</c>, one per attribute shape.
        /// </summary>
        private const string GeneratorSource = """
            using System.IO;
            using System.Threading.Tasks;
            using CloudNimble.Breakdance.Assemblies;

            namespace Consumer
            {
                public class Generators
                {
                    [BreakdanceBaseline]
                    public void Shared(string projectPath, string tfm) => Write(projectPath, "shared", tfm);

                    [BreakdanceBaseline(PerTfm = true)]
                    public static async Task PerTfm(string tfm, string projectPath)
                    {
                        await Task.Yield();
                        Write(projectPath, "pertfm", tfm);
                    }

                    [BreakdanceBaseline(PerTfm = true)]
                    public static void TfmOnly(string tfm) => Write(Directory.GetCurrentDirectory(), "tfmonly", tfm);

            #pragma warning disable BREAK7000
                    [BreakdanceManifestGenerator]
                    public void Legacy(string projectPath, string tfm) => Write(projectPath, "legacy", tfm);
            #pragma warning restore BREAK7000

                    private static void Write(string projectPath, string kind, string targetFramework)
                    {
                        var file = Path.Combine(projectPath, "Baselines", kind, targetFramework + ".txt");
                        Directory.CreateDirectory(Path.GetDirectoryName(file));
                        File.WriteAllText(file, targetFramework);
                    }
                }
            }
            """;

        private BreakdanceTestProject _testProject = null!;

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
        [DataRow("net10.0", "net10.0")]
        [DataRow("net11.0", "net11.0")]
        [DataRow("net12.0", "net11.0")]
        public void GenerateBaselines_RunsPerTfmEverywhereAndTheRestOnTheDefaultTargetFramework(string preferred, string expectedDefault)
        {
            BuildConsumer($"<TargetFrameworks>net10.0;net11.0</TargetFrameworks><BreakdanceDefaultTargetFramework>{preferred}</BreakdanceDefaultTargetFramework>", GeneratorSource);

            foreach (var tfm in new[] { "net10.0", "net11.0" })
            {
                var (exitCode, output) = Generate(tfm);
                exitCode.Should().Be(0, output);

                if (tfm != expectedDefault)
                {
                    output.Should().Contain($"[Breakdance] SKIP Generators.Shared (runs on {expectedDefault})");
                }
            }

            BaselineFiles("pertfm").Should().BeEquivalentTo(["net10.0", "net11.0"], "PerTfm = true runs for every target framework");
            BaselineFiles("shared").Should().BeEquivalentTo([expectedDefault], "PerTfm = false runs only for the default target framework");
            BaselineFiles("legacy").Should().BeEquivalentTo([expectedDefault], "[BreakdanceManifestGenerator] behaves like PerTfm = false");
        }

        [TestMethod]
        public void GenerateBaselines_PassesTheTargetFrameworkToTheParameterNamedTfm()
        {
            BuildConsumer("<TargetFrameworks>net10.0;net11.0</TargetFrameworks>", GeneratorSource);

            foreach (var tfm in new[] { "net10.0", "net11.0" })
            {
                var (exitCode, output) = Generate(tfm);
                exitCode.Should().Be(0, output);
            }

            BaselineFiles("pertfm").Should().BeEquivalentTo(["net10.0", "net11.0"], "parameters are matched by name, in any order");
            BaselineFiles("tfmonly").Should().BeEquivalentTo(["net10.0", "net11.0"], "a method may take only the target framework");
        }

        [TestMethod]
        public void Build_WithUnsupportedBaselineParameters_ReportsBreak0001()
        {
            _testProject.WriteSdkProject("<TargetFramework>net10.0</TargetFramework>", """
                using CloudNimble.Breakdance.Assemblies;

                namespace Consumer
                {
                    public class Generators
                    {
                        [BreakdanceBaseline]
                        public void NotString(string projectPath, int count) { }

                        [BreakdanceBaseline]
                        public void TwoTfms(string tfm, string TFM) { }

                        [BreakdanceBaseline]
                        public void TwoPaths(string projectPath, string targetFramework) { }

                #pragma warning disable BREAK7000
                        [BreakdanceManifestGenerator]
                        public void LegacyTwoPaths(string projectPath, string targetFramework) { }
                #pragma warning restore BREAK7000

                        [BreakdanceBaseline]
                        public void Supported(string tfm, string projectPath) { }
                    }
                }
                """);

            var (exitCode, output) = _testProject.Build();

            exitCode.Should().NotBe(0, output);
            output.Should().Contain("error BREAK1000: The baseline method 'Generators.NotString' cannot be called: parameter 'count' is not a string. Use at most two string parameters, one named 'tfm' for the target framework and one for the project directory.")
                .And.Contain("error BREAK1000: The baseline method 'Generators.TwoTfms' cannot be called: more than one parameter is named 'tfm'.")
                .And.Contain("error BREAK1000: The baseline method 'Generators.TwoPaths' cannot be called: parameters 'projectPath', 'targetFramework' would all receive the project directory")
                .And.Contain("error BREAK1000: The baseline method 'Generators.LegacyTwoPaths' cannot be called:")
                .And.NotContain("'Generators.Supported'");
        }

        [TestMethod]
        public void GenerateBaselines_WithAFailingGenerator_RunsTheOthersAndReturnsOne()
        {
            BuildConsumer("<TargetFramework>net10.0</TargetFramework>", """
                using System;
                using System.IO;
                using CloudNimble.Breakdance.Assemblies;

                namespace Consumer
                {
                    public static class Generators
                    {
                        [BreakdanceBaseline]
                        public static void Fails() => throw new InvalidOperationException("generator failure");

                        [BreakdanceBaseline]
                        public static void Succeeds(string projectPath) => File.WriteAllText(Path.Combine(projectPath, "succeeded.txt"), "ok");
                    }
                }
                """);

            var (exitCode, output) = Generate("net10.0");

            exitCode.Should().Be(1, output);
            output.Should().Contain("[Breakdance] FAIL Generators.Fails").And.Contain("generator failure");
            File.Exists(Path.Combine(_testProject.Directory, "succeeded.txt")).Should().BeTrue("one failing generator must not stop the others");
        }

        [TestMethod]
        [DataRow("Nope.Missing", "could not be found")]
        [DataRow("Consumer.Generators", "does not contain a suitable static 'Main' method")]
        public void Build_WithAnInvalidStartupObject_ReportsBreak2001(string startupObject, string problem)
        {
            _testProject.WriteSdkProject($"<TargetFramework>net10.0</TargetFramework><StartupObject>{startupObject}</StartupObject>", GeneratorSource);

            var (exitCode, output) = _testProject.Build();

            exitCode.Should().NotBe(0, output);
            output.Should().Contain($"error BREAK2001: The project's StartupObject '{startupObject}' {problem}. Set StartupObject to a type with a static Main.");
        }

        [TestMethod]
        [DataRow("net48")]
        [DataRow("net10.0")]
        public void Build_WithBreakdanceManifestGenerator_ReportsBreak7000(string targetFramework)
        {
            _testProject.WriteSdkProject($"<TargetFramework>{targetFramework}</TargetFramework>", """
                using CloudNimble.Breakdance.Assemblies;

                namespace Consumer
                {
                    public static class Generators
                    {
                        [BreakdanceManifestGenerator]
                        public static void Legacy() { }
                    }
                }
                """);

            var (exitCode, output) = _testProject.Build();

            exitCode.Should().Be(0, output);
            output.Should().Contain("warning BREAK7000: 'BreakdanceManifestGeneratorAttribute' is obsolete: 'Use [BreakdanceBaseline], which runs the method the same way.'")
                .And.NotContain("CS0618", "the polyfilled ObsoleteAttribute gives .NET Framework consumers the same id");
        }

        [TestMethod]
        public void EntryPoint_WithoutTheGenerateArgument_ForwardsToTheProjectsOwnMain()
        {
            BuildConsumer("<TargetFramework>net10.0</TargetFramework>", """
                namespace Consumer
                {
                    public static class Program
                    {
                        private static int Main(string[] args) => 42;
                    }
                }
                """);

            var (exitCode, output) = _testProject.RunDotNet(BreakdanceTestProject.OutputPath("net10.0", "Consumer.dll"));

            exitCode.Should().Be(42, output);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Lists the target frameworks that wrote a baseline of one kind.
        /// </summary>
        /// <param name="kind">The baseline folder written by the generator.</param>
        /// <returns>The file names without extension: one target framework moniker per file.</returns>
        private string[] BaselineFiles(string kind)
        {
            var folder = Path.Combine(_testProject.Directory, "Baselines", kind);
            return Directory.Exists(folder)
                ? Directory.GetFiles(folder).Select(Path.GetFileNameWithoutExtension).ToArray()!
                : [];
        }

        /// <summary>
        /// Writes and builds the consumer project, failing the test when the build fails.
        /// </summary>
        /// <param name="propertyXml">Property elements to set in the project.</param>
        /// <param name="source">The C# source of the project's single code file.</param>
        private void BuildConsumer(string propertyXml, string source)
        {
            _testProject.WriteSdkProject(propertyXml, source);

            var (exitCode, output) = _testProject.Build();
            exitCode.Should().Be(0, output);
        }

        /// <summary>
        /// Runs one target framework's build with <c>--breakdance-generate</c>.
        /// </summary>
        /// <param name="targetFramework">The target framework moniker.</param>
        /// <returns>The exit code and output.</returns>
        private (int ExitCode, string Output) Generate(string targetFramework)
        {
            return _testProject.RunDotNet($"\"{BreakdanceTestProject.OutputPath(targetFramework, "Consumer.dll")}\" --breakdance-generate");
        }

        #endregion

    }

}
