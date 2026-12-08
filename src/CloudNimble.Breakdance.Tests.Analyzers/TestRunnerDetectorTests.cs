using System;
using System.IO;
using CloudNimble.Breakdance.Tools;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Checks that <c>dotnet breakdance generate</c> picks the <c>dotnet test</c> mode the way the .NET SDK does, against real
    /// <c>global.json</c> files.
    /// </summary>
    [TestClass]
    public class TestRunnerDetectorTests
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
        [DataRow("""{ "test": { "runner": "Microsoft.Testing.Platform" } }""", true)]
        [DataRow("""{ "test": { "runner": "microsoft.testing.platform" } }""", true)]
        [DataRow("""{ "test": { "runner": "VSTest" } }""", false)]
        [DataRow("""{ "test": { } }""", false)]
        [DataRow("""{ "sdk": { "version": "11.0.100" } }""", false)]
        [DataRow("""
            {
                // The runner for dotnet test.
                "test": { "runner": "Microsoft.Testing.Platform", },
            }
            """, true)]
        public void UsesTestingPlatform_ReadsTheRunnerFromGlobalJson(string globalJson, bool expected)
        {
            File.WriteAllText(Path.Combine(_testProject.Directory, "global.json"), globalJson);

            TestRunnerDetector.UsesTestingPlatform(_testProject.Directory).Should().Be(expected);
        }

        [TestMethod]
        public void UsesTestingPlatform_UsesTheNearestGlobalJsonInAParentFolder()
        {
            File.WriteAllText(Path.Combine(_testProject.Directory, "global.json"), """{ "test": { "runner": "Microsoft.Testing.Platform" } }""");
            var nested = Directory.CreateDirectory(Path.Combine(_testProject.Directory, "src", "Tests")).FullName;

            TestRunnerDetector.UsesTestingPlatform(nested).Should().BeTrue();
        }

        [TestMethod]
        public void UsesTestingPlatform_WithAnUnsupportedRunner_Throws()
        {
            File.WriteAllText(Path.Combine(_testProject.Directory, "global.json"), """{ "test": { "runner": "NUnitLite" } }""");

            var act = () => TestRunnerDetector.UsesTestingPlatform(_testProject.Directory);

            act.Should().Throw<InvalidOperationException>().WithMessage("*'NUnitLite'*");
        }

        #endregion

    }

}
