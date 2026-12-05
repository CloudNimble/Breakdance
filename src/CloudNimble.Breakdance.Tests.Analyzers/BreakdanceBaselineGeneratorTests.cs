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
        public void Build_WithBaselineMethodsTheGeneratedCodeCannotCall_ReportsBreak1100AndBreak1101_AndLeavesThemOut()
        {
            _testProject.WriteSdkProject("<TargetFramework>net10.0</TargetFramework>", """
                using CloudNimble.Breakdance.Assemblies;

                namespace Consumer
                {
                    public class Generators
                    {
                        [BreakdanceBaseline]
                        private static void Hidden() { }

                        [BreakdanceBaseline]
                        protected void Guarded() { }

                        [BreakdanceBaseline]
                        public static void Generic<T>() { }

                        [BreakdanceBaseline]
                        internal static void Internal() { }

                        private class Nested
                        {
                            [BreakdanceBaseline]
                            public static void InNested() { }
                        }
                    }

                    public abstract class AbstractGenerators
                    {
                        [BreakdanceBaseline]
                        public void OnAbstract() { }

                        [BreakdanceBaseline]
                        public static void StaticOnAbstract() { }
                    }

                    public class NoParameterlessConstructor
                    {
                        public NoParameterlessConstructor(int value) { }

                        [BreakdanceBaseline]
                        public void NeedsConstructor() { }
                    }

                    public class OptionalConstructor
                    {
                        public OptionalConstructor(int value = 0) { }

                        [BreakdanceBaseline]
                        public void Creatable() { }
                    }

                    public class GenericGenerators<T>
                    {
                        [BreakdanceBaseline]
                        public static void InGeneric() { }
                    }

                    file static class FileLocalGenerators
                    {
                        [BreakdanceBaseline]
                        public static void InFile() { }
                    }
                }
                """);

            var (exitCode, output) = _testProject.Build();

            exitCode.Should().NotBe(0, output);
            output.Should().Contain("error BREAK1100: The baseline method 'Generators.Hidden' cannot be called, because the method is private. Make the method public.")
                .And.Contain("error BREAK1100: The baseline method 'Generators.Guarded' cannot be called, because the method is protected. Make the method public.")
                .And.Contain("error BREAK1100: The baseline method 'Nested.InNested' cannot be called, because its class 'Generators.Nested' is private. Make its class 'Generators.Nested' public.")
                .And.Contain("error BREAK1101: The baseline method 'Generators.Generic' cannot be called, because the method is generic. Make it a non-generic static method of a non-generic class.")
                .And.Contain("error BREAK1101: The baseline method 'AbstractGenerators.OnAbstract' cannot be called, because its class 'AbstractGenerators' is abstract.")
                .And.Contain("error BREAK1101: The baseline method 'NoParameterlessConstructor.NeedsConstructor' cannot be called, because its class 'NoParameterlessConstructor' has no public parameterless constructor.")
                .And.Contain("error BREAK1101: The baseline method 'GenericGenerators.InGeneric' cannot be called, because its class 'GenericGenerators<T>' is generic.")
                .And.Contain("error BREAK1100: The baseline method 'FileLocalGenerators.InFile' cannot be called, because its class 'FileLocalGenerators' is file-local. Make its class 'FileLocalGenerators' public.");
            output.Should().NotContain("error CS", "the generated code leaves out every method it cannot call")
                .And.NotContain("'Generators.Internal'", "the generated code is in the same assembly, so internal is enough")
                .And.NotContain("'AbstractGenerators.StaticOnAbstract'", "a static method needs no instance")
                .And.NotContain("'OptionalConstructor.Creatable'", "new OptionalConstructor() compiles");
        }

        [TestMethod]
        public void GenerateBaselines_WithMethodsThatReturnValues_ReportsBreak1001_AndStillRunsThem()
        {
            _testProject.WriteSdkProject("<TargetFramework>net10.0</TargetFramework>", """
                using System.IO;
                using System.Threading.Tasks;
                using CloudNimble.Breakdance.Assemblies;

                namespace Consumer
                {
                    public static class Generators
                    {
                        [BreakdanceBaseline]
                        public static string WriteText(string projectPath)
                        {
                            File.WriteAllText(Path.Combine(projectPath, "text.txt"), "ok");
                            return "ignored";
                        }

                        [BreakdanceBaseline]
                        public static async Task<int> WriteTextAsync(string projectPath)
                        {
                            await File.WriteAllTextAsync(Path.Combine(projectPath, "async.txt"), "ok");
                            return 1;
                        }

                        [BreakdanceBaseline]
                        public static ValueTask WriteValueTask(string projectPath) => ValueTask.CompletedTask;
                    }
                }
                """);

            var (buildExitCode, buildOutput) = _testProject.Build();
            buildExitCode.Should().Be(0, buildOutput);
            buildOutput.Should().Contain("warning BREAK1001: The baseline method 'Generators.WriteText' returns string, which Breakdance does not use. Change the return type to void.")
                .And.Contain("warning BREAK1001: The baseline method 'Generators.WriteTextAsync' returns Task<int>, which Breakdance does not use. Change the return type to Task.")
                .And.NotContain("'Generators.WriteValueTask'");

            var (exitCode, output) = Generate("net10.0");

            exitCode.Should().Be(0, output);
            File.Exists(Path.Combine(_testProject.Directory, "text.txt")).Should().BeTrue("BREAK1001 is a warning: the method still runs");
            File.Exists(Path.Combine(_testProject.Directory, "async.txt")).Should().BeTrue("a Task<T> is still awaited");
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Main without registration")]
        [DataRow(true, DisplayName = "Main calls BreakdanceForMtp.AddExtensions")]
        public void Build_WithACustomTestingPlatformMain_ReportsBreak2100UnlessItRegistersBreakdance(bool registers)
        {
            // AddMSTest and AddSelfRegisteredExtensions together throw (spec 01 §10), so a Main like this one registers Breakdance alone.
            _testProject.WriteSdkProject(
                "<TargetFramework>net10.0</TargetFramework><EnableMSTestRunner>true</EnableMSTestRunner><GenerateTestingPlatformEntryPoint>false</GenerateTestingPlatformEntryPoint>",
                $$"""
                using System.IO;
                using System.Threading.Tasks;
                using CloudNimble.Breakdance.Assemblies;
                using Microsoft.Testing.Platform.Builder;
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                namespace Consumer
                {
                    internal static class Program
                    {
                        public static async Task<int> Main(string[] args)
                        {
                            var builder = await TestApplication.CreateBuilderAsync(args);
                            builder.AddMSTest(() => new[] { typeof(Program).Assembly });
                            {{(registers ? "BreakdanceForMtp.AddExtensions(builder, args);" : string.Empty)}}
                            using var app = await builder.BuildAsync();
                            return await app.RunAsync();
                        }
                    }

                    public static class Generators
                    {
                        [BreakdanceBaseline]
                        public static void Write(string projectPath) => File.WriteAllText(Path.Combine(projectPath, "generated.txt"), "ok");
                    }

                    [TestClass]
                    public class Tests
                    {
                        [TestMethod]
                        public void Passes() { }
                    }
                }
                """,
                $"""
                {BreakdanceTestProject.TestingPlatformReference}
                <PackageReference Include="MSTest" Version="4.*" />
                """);

            var (buildExitCode, buildOutput) = _testProject.Build();
            buildExitCode.Should().Be(0, buildOutput);

            if (!registers)
            {
                buildOutput.Should().Contain("warning BREAK2100: The Main in 'Consumer.Program' does not register Breakdance with Microsoft.Testing.Platform, so baselines cannot be generated. Call BreakdanceForMtp.AddExtensions(builder, args) in Main.");
                return;
            }

            buildOutput.Should().NotContain("BREAK2100");

            var (exitCode, output) = Generate("net10.0");

            exitCode.Should().Be(0, output);
            File.Exists(Path.Combine(_testProject.Directory, "generated.txt")).Should().BeTrue("the Main registered Breakdance, so --breakdance-generate ran the generators");
        }

        [TestMethod]
        public void Build_WithTheGeneratedTestingPlatformEntryPoint_DoesNotReportBreak2100()
        {
            _testProject.WriteSdkProject("<TargetFramework>net10.0</TargetFramework><EnableMSTestRunner>true</EnableMSTestRunner>", """
                namespace Consumer
                {
                    [Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
                    public class Tests
                    {
                        [Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]
                        public void Passes() { }
                    }
                }
                """, $"""
                {BreakdanceTestProject.TestingPlatformReference}
                <PackageReference Include="MSTest" Version="4.*" />
                """);

            var (exitCode, output) = _testProject.Build();

            exitCode.Should().Be(0, output);
            output.Should().NotContain("BREAK2100", "the entry point Microsoft.Testing.Platform generates calls AddSelfRegisteredExtensions");
        }

        [TestMethod]
        [DataRow(true, DisplayName = "Microsoft.Testing.Platform: rejected")]
        [DataRow(false, DisplayName = "VSTest: exempt")]
        public void Build_WithAnAdapterOnMicrosoftTestingPlatform1_ReportsBreak0100OnlyOnMicrosoftTestingPlatform(bool testingPlatform)
        {
            // NUnit3TestAdapter 5.x brings Microsoft.Testing.Extensions.* 1.9.0 (spec 01 §13). VSTest projects never run on the
            // platform, so the same adapter is fine there.
            _testProject.WriteSdkProject(
                $"<TargetFramework>net10.0</TargetFramework>{(testingPlatform ? "<EnableNUnitRunner>true</EnableNUnitRunner>" : string.Empty)}",
                """
                namespace Consumer
                {
                    [NUnit.Framework.TestFixture]
                    public class Tests
                    {
                        [NUnit.Framework.Test]
                        public void Passes() { }
                    }
                }
                """,
                $"""
                {BreakdanceTestProject.TestingPlatformReference}
                <PackageReference Include="NUnit" Version="4.*" />
                <PackageReference Include="NUnit3TestAdapter" Version="5.2.0" />
                <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.*" />
                """);

            var (exitCode, output) = _testProject.Build();

            if (testingPlatform)
            {
                exitCode.Should().NotBe(0, output);
                output.Should().MatchRegex(@"error BREAK0100: Breakdance requires Microsoft\.Testing\.Platform 2\.0, but the project references 'Microsoft\.Testing\.Extensions\.\w+ 1\.9\.0\.0'\. Update the test framework packages to versions built on Microsoft\.Testing\.Platform 2\.");
            }
            else
            {
                output.Should().NotContain("BREAK0100", "VSTest projects are exempt");
            }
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
