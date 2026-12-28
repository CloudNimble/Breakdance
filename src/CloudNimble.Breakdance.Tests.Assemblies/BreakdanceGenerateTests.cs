using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    /// <summary>
    /// Tests the functionality of <see cref="BreakdanceGenerate"/>.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BreakdanceGenerateTests
    {

        #region Public Methods

        [TestMethod]
        public void FindProjectDirectory_ReturnsTheNearestProjectWalkingUpFromTheStart()
        {
            var root = CreateTempDirectory();
            try
            {
                File.WriteAllText(Path.Combine(root, "Outer.csproj"), "<Project />");
                var project = Path.Combine(root, "project");
                var start = Path.Combine(project, "bin", "Debug", "net10.0");
                Directory.CreateDirectory(start);
                File.WriteAllText(Path.Combine(project, "Inner.csproj"), "<Project />");
                var boundary = Path.Combine(start, BreakdanceGenerate.ProjectDirectoryRelative);

                BreakdanceGenerate.FindProjectDirectory(start, boundary)
                    .Should().Be(Path.GetFullPath(project));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void FindProjectDirectory_DoesNotClimbAboveTheBoundaryToAForeignProject()
        {
            var root = CreateTempDirectory();
            try
            {
                File.WriteAllText(Path.Combine(root, "Outer.csproj"), "<Project />");
                var project = Path.Combine(root, "project");
                var start = Path.Combine(project, "bin", "Debug", "net10.0");
                Directory.CreateDirectory(start);
                var boundary = Path.Combine(start, BreakdanceGenerate.ProjectDirectoryRelative);

                BreakdanceGenerate.FindProjectDirectory(start, boundary).Should().BeNull();
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void IsRequested_WhenASingleFilterUidContainsTheMethodPrefix_IsTrue()
        {
            BreakdanceGenerate.IsRequestedFrom(["testhost.dll", "--filter-uid", "Host." + BreakdanceGenerate.MethodPrefix + "WriteHostBuilderOutputLog"])
                .Should().BeTrue();
        }

        [TestMethod]
        public void IsRequested_WhenASingleFilterUidDoesNotContainTheMethodPrefix_IsFalse()
        {
            BreakdanceGenerate.IsRequestedFrom(["testhost.dll", "--filter-uid", "Host.HostBuilder_MatchesBaseline"])
                .Should().BeFalse();
        }

        [TestMethod]
        public void IsRequested_WhenFilterUidIsRepeated_IsFalse()
        {
            BreakdanceGenerate.IsRequestedFrom(
                [
                    "testhost.dll",
                    "--filter-uid",
                    "Host." + BreakdanceGenerate.MethodPrefix + "WriteHostBuilderOutputLog",
                    "--filter-uid",
                    "Host.HostBuilder_MatchesBaseline"
                ]).Should().BeFalse();
        }

        [TestMethod]
        public void IsRequested_WhenTheEnvironmentVariableIsTrue_IsTrue()
        {
            WithEnvironmentVariable(BreakdanceGenerate.EnvironmentVariable, "true", () => BreakdanceGenerate.IsRequested.Should().BeTrue());
        }

        [TestMethod]
        public void IsRequested_WhenTheEnvironmentVariableIsAbsent_IsFalse()
        {
            WithEnvironmentVariable(BreakdanceGenerate.EnvironmentVariable, null, () => BreakdanceGenerate.IsRequested.Should().BeFalse());
        }

        [TestMethod]
        public void IsRequested_WhenTwoFilterUidsArePresent_IsFalse()
        {
            BreakdanceGenerate.IsRequestedFrom(
                [
                    "testhost.dll",
                    "--filter-uid",
                    "Host." + BreakdanceGenerate.MethodPrefix + "WriteHostBuilderOutputLog",
                    "Host.HostBuilder_MatchesBaseline"
                ]).Should().BeFalse();
        }

        [TestMethod]
        public void ProjectPath_FindsTheProjectDirectoryFromTheTestAssembly()
        {
            var projectPath = BreakdanceGenerate.ProjectPath;
            Directory.EnumerateFiles(projectPath, "Breakdance.Tests.Assemblies.csproj").Should().ContainSingle();
        }

        [TestMethod]
        public void ProjectPath_UsesTheRelativeDirectoryConstant()
        {
            var resolved = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, BreakdanceGenerate.ProjectDirectoryRelative));
            Directory.EnumerateFiles(resolved, "Breakdance.Tests.Assemblies.csproj").Should().ContainSingle();
            Path.GetFullPath(BreakdanceGenerate.ProjectPath).Should().Be(resolved);
        }

        [TestMethod]
        public void EnsureGenerateIdentity_WhenTheGeneratedRegistryIsLoaded_SetsTheApplicationAndTargetFramework()
        {
            var previousApplication = BreakdanceGenerate.Application;
            var previousTargetFramework = BreakdanceGenerate.TargetFramework;
            try
            {
                BreakdanceGenerate.Application = null;
                BreakdanceGenerate.TargetFramework = null;

                BreakdanceGenerate.EnsureGenerateIdentity();

                var assemblyName = typeof(BreakdanceGenerateTests).Assembly.GetName().Name;
                BreakdanceGenerate.TargetFramework.Should().NotBeNullOrWhiteSpace();
                BreakdanceGenerate.Application.Should().Be($"{assemblyName} ({BreakdanceGenerate.TargetFramework})");
            }
            finally
            {
                BreakdanceGenerate.Application = previousApplication;
                BreakdanceGenerate.TargetFramework = previousTargetFramework;
            }
        }

        [TestMethod]
        public void EnsureGenerateIdentity_WhenTheApplicationIsAlreadySet_LeavesItUnchanged()
        {
            var previousApplication = BreakdanceGenerate.Application;
            var previousTargetFramework = BreakdanceGenerate.TargetFramework;
            try
            {
                BreakdanceGenerate.Application = "Already.Set (net10.0)";
                BreakdanceGenerate.TargetFramework = "net10.0";

                BreakdanceGenerate.EnsureGenerateIdentity();

                BreakdanceGenerate.Application.Should().Be("Already.Set (net10.0)");
                BreakdanceGenerate.TargetFramework.Should().Be("net10.0");
            }
            finally
            {
                BreakdanceGenerate.Application = previousApplication;
                BreakdanceGenerate.TargetFramework = previousTargetFramework;
            }
        }

        [TestMethod]
        public void Run_WritesOkAndInvokesTheAction()
        {
            var called = false;
            var writer = new StringWriter();
            var original = Console.Out;
            try
            {
                Console.SetOut(writer);
                BreakdanceGenerate.Run("Generators.Shared", () => called = true);
            }
            finally
            {
                Console.SetOut(original);
            }

            called.Should().BeTrue();
            writer.ToString().Should().Contain("[Breakdance] OK   Generators.Shared");
        }

        [TestMethod]
        public void Run_WhenTheActionThrows_WritesFailAndRethrows()
        {
            var writer = new StringWriter();
            var original = Console.Error;
            try
            {
                Console.SetError(writer);
                Action act = () => BreakdanceGenerate.Run("Generators.Fails", () => throw new InvalidOperationException("generator failure"));
                act.Should().Throw<InvalidOperationException>().WithMessage("generator failure");
            }
            finally
            {
                Console.SetError(original);
            }

            writer.ToString().Should().Contain("[Breakdance] FAIL Generators.Fails").And.Contain("generator failure");
        }

        [TestMethod]
        public async Task RunAsync_WritesOkAndInvokesTheAction()
        {
            var called = false;
            var writer = new StringWriter();
            var original = Console.Out;
            try
            {
                Console.SetOut(writer);
                await BreakdanceGenerate.RunAsync("Generators.PerTfm", () =>
                {
                    called = true;
                    return Task.CompletedTask;
                });
            }
            finally
            {
                Console.SetOut(original);
            }

            called.Should().BeTrue();
            writer.ToString().Should().Contain("[Breakdance] OK   Generators.PerTfm");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates a uniquely named directory under the system temp folder.
        /// </summary>
        /// <returns>The full path of the new directory.</returns>
        private static string CreateTempDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "Breakdance_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        /// <summary>
        /// Sets an environment variable for the duration of <paramref name="action"/> and restores it afterward.
        /// </summary>
        /// <param name="name">The variable to set.</param>
        /// <param name="value">The value to set, or <see langword="null"/> to clear.</param>
        /// <param name="action">The assertions to run while the variable is set.</param>
        private static void WithEnvironmentVariable(string name, string value, Action action)
        {
            var previous = Environment.GetEnvironmentVariable(name);
            try
            {
                Environment.SetEnvironmentVariable(name, value);
                action();
            }
            finally
            {
                Environment.SetEnvironmentVariable(name, previous);
            }
        }

        #endregion

    }

}
