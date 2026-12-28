using System;
using System.IO;
using CloudNimble.Breakdance.Tools;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Runs <c>dotnet breakdance upgrade</c> on a Breakdance 10 solution that was never restored: a shared test base that
    /// redeclares MSTest's <c>TestContext</c>, readers in two other projects, <c>[BreakdanceManifestGenerator]</c>, and the
    /// obsolete assembly attribute in all three projects, each targeting net10.0 and net11.0.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class Breakdance10UpgradeTests
    {

        #region Fields

        private const string AssemblyAttribute = "CloudNimble.Breakdance.Assemblies.BreakdanceTestAssemblyAttribute";

        private BreakdanceTestProject _testProject = null!;

        #endregion

        #region Public Methods

        [TestInitialize]
        public void TestInitialize() => _testProject = new BreakdanceTestProject();

        [TestCleanup]
        public void TestCleanup() => _testProject.Dispose();

        [TestMethod]
        public void Upgrade_FixesTheBreakdance10SolutionWithoutARestore_AndTheTestsStillPass()
        {
            WriteSolution();
            File.Exists(Path.Combine(_testProject.Directory, "Shared", "obj", "project.assets.json")).Should().BeFalse();

            var (exitCode, output) = RunUpgrade();
            exitCode.Should().Be(0, output);

            var shared = File.ReadAllText(Path.Combine(_testProject.Directory, "Shared", "FixtureTestBase.cs"));
            shared.Should().Contain("public class FixtureTestBase : BreakdanceTestBase")
                .And.NotContain("TestContext TestContext");
            CountOf(shared, "class FixtureTestBase").Should().Be(1);

            var core = File.ReadAllText(Path.Combine(_testProject.Directory, "Core", "CoreTests.cs"));
            core.Should().Contain("partial class CoreTests")
                .And.Contain("CurrentTestContext.WriteLine(\"core\")")
                .And.Contain("[BreakdanceBaseline]")
                .And.NotContain("BreakdanceManifestGenerator");
            CountOf(core, "CurrentTestContext.WriteLine(\"core\")").Should().Be(1);

            var mintlify = File.ReadAllText(Path.Combine(_testProject.Directory, "Mintlify", "MintlifyTests.cs"));
            mintlify.Should().Contain("CurrentTestContext.WriteLine(CurrentTestContext.FullyQualifiedTestClassName)")
                .And.NotContain(" TestContext.").And.NotContain("(TestContext.");

            foreach (var project in new[] { "Shared", "Core", "Mintlify" })
            {
                var projectFile = File.ReadAllText(Path.Combine(_testProject.Directory, project, project + ".csproj"));
                projectFile.Should().Contain("<LangVersion>14</LangVersion>")
                    .And.NotContain(AssemblyAttribute);
            }

            var (buildExitCode, buildOutput) = _testProject.RunDotNet($"build -c {BreakdanceTestProject.Configuration}");
            buildExitCode.Should().Be(0, buildOutput);
            buildOutput.Should().NotContain("warning BREAK").And.NotContain("error BREAK");

            foreach (var project in new[] { "Core", "Mintlify" })
            {
                foreach (var framework in new[] { "net10.0", "net11.0" })
                {
                    var application = Path.Combine(_testProject.Directory, project, BreakdanceTestProject.OutputPath(framework, project + ".dll"));
                    var (testExitCode, testOutput) = _testProject.RunDotNet($"\"{application}\"");
                    testExitCode.Should().Be(0, testOutput);
                }
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Counts the non-overlapping occurrences of <paramref name="value"/> in <paramref name="text"/>.
        /// </summary>
        /// <param name="text">The text to search.</param>
        /// <param name="value">The text to count.</param>
        /// <returns>The count.</returns>
        private static int CountOf(string text, string value)
        {
            var count = 0;
            var index = 0;
            while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += value.Length;
            }

            return count;
        }

        /// <summary>
        /// Runs the built <c>dotnet breakdance upgrade</c> on the test folder.
        /// </summary>
        /// <returns>The tool's exit code and output.</returns>
        private (int ExitCode, string Output) RunUpgrade()
        {
            var tool = Path.Combine(BreakdanceTestProject.SourceRoot, "CloudNimble.Breakdance.Tools", "bin", BreakdanceTestProject.Configuration, "net10.0", "Breakdance.Tools.dll");
            return _testProject.RunDotNet($"\"{tool}\" upgrade -path \"{_testProject.Directory}\"");
        }

        /// <summary>
        /// Packs Breakdance.Assemblies under a version no other build uses, and writes the unrestored Breakdance 10 solution.
        /// </summary>
        private void WriteSolution()
        {
            var version = $"9.9.9-test.{Guid.NewGuid():N}";
            var feed = Path.Combine(_testProject.Directory, "feed");
            var projectPath = Path.Combine(BreakdanceTestProject.SourceRoot, "CloudNimble.Breakdance.Assemblies");
            var (exitCode, output) = _testProject.RunDotNet(
                $"pack \"{projectPath}\" -c {BreakdanceTestProject.Configuration} --no-build -o \"{feed}\" -p:PackageVersion={version}");
            exitCode.Should().Be(0, output);

            var userCache = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
            File.WriteAllText(Path.Combine(_testProject.Directory, "nuget.config"), $"""
                <configuration>
                  <config>
                    <add key="globalPackagesFolder" value="{Path.Combine(_testProject.Directory, "packages")}" />
                  </config>
                  <fallbackPackageFolders>
                    <add key="user" value="{userCache}" />
                  </fallbackPackageFolders>
                  <packageSources>
                    <clear />
                    <add key="local" value="{feed}" />
                    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                  </packageSources>
                </configuration>
                """);
            File.WriteAllText(Path.Combine(_testProject.Directory, "global.json"), """{ "test": { "runner": "Microsoft.Testing.Platform" } }""");
            File.WriteAllText(Path.Combine(_testProject.Directory, "Fixture.slnx"), """
                <Solution>
                  <Project Path="Shared/Shared.csproj" />
                  <Project Path="Core/Core.csproj" />
                  <Project Path="Mintlify/Mintlify.csproj" />
                </Solution>
                """);

            WriteProject("Shared", version, library: true);
            WriteProject("Core", version, library: false);
            WriteProject("Mintlify", version, library: false);

            File.WriteAllText(Path.Combine(_testProject.Directory, "Shared", "FixtureTestBase.cs"), """
                using CloudNimble.Breakdance.Assemblies;
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                public class FixtureTestBase : BreakdanceTestBase
                {
                    public new required TestContext TestContext { get; set; }
                }
                """);
            File.WriteAllText(Path.Combine(_testProject.Directory, "Core", "CoreTests.cs"), """
                using CloudNimble.Breakdance.Assemblies;
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                [TestClass]
                public class CoreTests : FixtureTestBase
                {
                    [TestMethod]
                    public void ReadsTheContext()
                    {
                        TestContext.WriteLine("core");
                    }

                    [BreakdanceManifestGenerator]
                    public static void WriteTheManifest()
                    {
                    }
                }
                """);
            File.WriteAllText(Path.Combine(_testProject.Directory, "Mintlify", "MintlifyTests.cs"), """
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                [TestClass]
                public class MintlifyTests : FixtureTestBase
                {
                    [TestMethod]
                    public void ReadsTheClassName()
                    {
                        TestContext.WriteLine(TestContext.FullyQualifiedTestClassName);
                    }
                }
                """);
        }

        /// <summary>
        /// Writes one project of the fixture.
        /// </summary>
        /// <param name="name">The project name, which is also its folder.</param>
        /// <param name="version">The packed Breakdance.Assemblies version.</param>
        /// <param name="library"><see langword="true"/> for the shared library; <see langword="false"/> for a test application.</param>
        private void WriteProject(string name, string version, bool library)
        {
            var folder = Directory.CreateDirectory(Path.Combine(_testProject.Directory, name)).FullName;
            var outputType = library ? "" : "\n    <OutputType>Exe</OutputType>\n    <EnableMSTestRunner>true</EnableMSTestRunner>";
            var reference = library ? "" : "\n    <ProjectReference Include=\"../Shared/Shared.csproj\" />";
            File.WriteAllText(Path.Combine(folder, name + ".csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFrameworks>net10.0;net11.0</TargetFrameworks>
                    <LangVersion>12</LangVersion>{outputType}
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="{PackageUpgrader.AssembliesPackageId}" Version="{version}" />
                    <PackageReference Include="MSTest" Version="4.*" />
                    <AssemblyAttribute Include="{AssemblyAttribute}" />{reference}
                  </ItemGroup>
                </Project>
                """);
        }

        #endregion

    }

}
