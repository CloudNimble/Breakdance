using System;
using System.IO;
using CloudNimble.Breakdance.Tools;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Runs <c>dotnet breakdance upgrade</c> on a solution that gets Breakdance from packages, as a user's does.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class PackageUpgraderTests
    {

        #region Fields

        private BreakdanceTestProject _testProject = null!;

        #endregion

        #region Public Methods

        [TestInitialize]
        public void TestInitialize() => _testProject = new BreakdanceTestProject();

        [TestCleanup]
        public void TestCleanup() => _testProject.Dispose();

        [TestMethod]
        [DataRow(false, DisplayName = "Literal version")]
        [DataRow(true, DisplayName = "Version from an MSBuild property")]
        public void Upgrade_MovesTheCodeOffBreakdanceMSTestBase_SwapsThePackages_AndTheTestsStillPass(bool versionFromProperty)
        {
            var version = WriteConsumer(versionFromProperty);
            var versionText = versionFromProperty ? "$(BreakdanceVersion)" : version;
            var consumer = Path.Combine(_testProject.Directory, "Consumer.Tests");

            var (beforeExitCode, beforeOutput) = _testProject.RunDotNet($"build -c {BreakdanceTestProject.Configuration}");
            beforeExitCode.Should().Be(0, beforeOutput);
            beforeOutput.Should().Contain("warning BREAK7001");

            var (exitCode, output) = RunUpgrade();
            exitCode.Should().Be(0, output);
            output.Should().Contain($"Replaced {PackageUpgrader.LegacyPackageId} with {PackageUpgrader.AssembliesPackageId}");
            var projectFile = File.ReadAllText(Path.Combine(consumer, "Consumer.Tests.csproj"));
            projectFile.Should().Contain($"<PackageReference Include=\"{PackageUpgrader.AssembliesPackageId}\" Version=\"{versionText}\" />")
                .And.NotContain(PackageUpgrader.LegacyPackageId);

            var source = File.ReadAllText(Path.Combine(consumer, "OrdersTests.cs"));
            source.Should().Contain("public class OrdersTests : BreakdanceTestBase")
                .And.Contain("await CurrentTestContext.LogAndReturnMessageContentAsync(response)");

            var (afterExitCode, afterOutput) = _testProject.RunDotNet($"build -c {BreakdanceTestProject.Configuration}");
            afterExitCode.Should().Be(0, afterOutput);
            afterOutput.Should().NotContain("warning BREAK").And.NotContain("warning CS0618");

            // Microsoft.Testing.Platform exits with 8 when no test ran, so 0 means the tests ran and passed.
            var testApplication = Path.Combine(consumer, BreakdanceTestProject.OutputPath("net10.0", "Consumer.Tests.dll"));
            var (testExitCode, testOutput) = _testProject.RunDotNet($"\"{testApplication}\"");
            testExitCode.Should().Be(0, testOutput);

            RunUpgrade().Output.Should().Contain($"No project references {PackageUpgrader.LegacyPackageId}");
        }

        #endregion

        #region Private Methods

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
        /// Packs Breakdance.Assemblies, Breakdance.DotHttp and Breakdance.Extensions.MSTest2 under a version no other build uses,
        /// and writes a solution whose MSTest project uses <c>BreakdanceMSTestBase</c> from that package.
        /// </summary>
        /// <param name="versionFromProperty">
        /// <see langword="true"/> to reference the package with <c>Version="$(BreakdanceVersion)"</c>, a property the project sets;
        /// <see langword="false"/> to write the version itself.
        /// </param>
        /// <returns>The packed version.</returns>
        /// <remarks>
        /// The unique version, the test folder's own NuGet cache and the local feed keep NuGet from reusing a Breakdance package from
        /// an earlier build; the user's cache is a fallback for everything else.
        /// </remarks>
        private string WriteConsumer(bool versionFromProperty)
        {
            var version = $"9.9.9-test.{Guid.NewGuid():N}";
            var feed = Path.Combine(_testProject.Directory, "feed");
            string[] projects = ["CloudNimble.Breakdance.Assemblies", "CloudNimble.Breakdance.DotHttp", "CloudNimble.Breakdance.Extensions.MSTest2"];
            foreach (var project in projects)
            {
                var projectPath = Path.Combine(BreakdanceTestProject.SourceRoot, project);
                var (exitCode, output) = _testProject.RunDotNet(
                    $"pack \"{projectPath}\" -c {BreakdanceTestProject.Configuration} --no-build -o \"{feed}\" -p:PackageVersion={version}");
                exitCode.Should().Be(0, output);
            }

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
            File.WriteAllText(Path.Combine(_testProject.Directory, "Consumer.slnx"), """<Solution><Project Path="Consumer.Tests/Consumer.Tests.csproj" /></Solution>""");

            var consumer = Directory.CreateDirectory(Path.Combine(_testProject.Directory, "Consumer.Tests")).FullName;
            File.WriteAllText(Path.Combine(consumer, "Consumer.Tests.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Exe</OutputType>
                    <EnableMSTestRunner>true</EnableMSTestRunner>
                    <BreakdanceVersion>{version}</BreakdanceVersion>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="{PackageUpgrader.LegacyPackageId}" Version="{(versionFromProperty ? "$(BreakdanceVersion)" : version)}" />
                    <PackageReference Include="MSTest" Version="4.*" />
                  </ItemGroup>
                </Project>
                """);
            File.WriteAllText(Path.Combine(consumer, "OrdersTests.cs"), """
                using System.Net.Http;
                using System.Threading.Tasks;
                using CloudNimble.Breakdance.Extensions.MSTest2;
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                [assembly: Parallelize(Workers = 4, Scope = ExecutionScope.MethodLevel)]

                [TestClass]
                public class OrdersTests : BreakdanceMSTestBase
                {
                    [TestMethod]
                    public async Task GetOrder_LogsTheResponse()
                    {
                        var response = new HttpResponseMessage { Content = new StringContent("order 1") };
                        Assert.AreEqual("order 1", await TestContext.LogAndReturnMessageContentAsync(response));
                        Assert.AreEqual(nameof(GetOrder_LogsTheResponse), this.TestContext.TestName);
                    }
                }
                """);

            return version;
        }

        #endregion

    }

}
