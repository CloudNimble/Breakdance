using System;
using System.IO;
using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    [TestClass]
    public class PublicApiBaselineHelpersTests
    {

        #region Fields

        private const string AssemblyFileName = "CloudNimble.Breakdance.Assemblies.dll";

        private string _projectPath = null!;

        #endregion

        #region Properties

        private static string AssemblyPath => Path.Combine(AppContext.BaseDirectory, AssemblyFileName);

        #endregion

        #region Public Methods

        [TestInitialize]
        public void TestInitialize()
        {
            _projectPath = Path.Combine(Path.GetTempPath(), $"bd_{Guid.NewGuid():N}");
        }

        [TestCleanup]
        public void TestCleanup()
        {
            if (Directory.Exists(_projectPath))
            {
                Directory.Delete(_projectPath, true);
            }
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_GetBaselinePath_UsesTheTargetFrameworkFolderAndAssemblyName()
        {
            PublicApiBaselineHelpers.GetBaselinePath("root", "net10.0", "MyLib.dll")
                .Should().Be(Path.Combine("root", "Baselines", "net10.0", "MyLib.txt"));
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_GetReport_IsPortable()
        {
            var report = PublicApiBaselineHelpers.GetReport(AssemblyPath, PublicApiBaselineHelpers.AllTypesFilter);

            report.Should().NotBeNullOrWhiteSpace();
            report.Should().Contain($"\n{AssemblyFileName}\n", "the header names the assembly file, not the path it was loaded from");
            report.Should().NotContain(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            report.Should().NotContain("\r");
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_GetReport_FiltersTypesByPattern()
        {
            var report = PublicApiBaselineHelpers.GetReport(AssemblyPath, "CloudNimble.Breakdance.Assemblies.PublicApi*, CloudNimble.Breakdance.Assemblies.BreakdanceBaselineAttribute");

            report.Should().Contain("class CloudNimble.Breakdance.Assemblies.PublicApiBaselineHelpers")
                .And.Contain("class CloudNimble.Breakdance.Assemblies.PublicApiHelpers")
                .And.Contain("class CloudNimble.Breakdance.Assemblies.BreakdanceBaselineAttribute")
                .And.NotContain("class CloudNimble.Breakdance.Assemblies.BreakdanceTestAssemblyAttribute");
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_GetReport_FilterMatchingNothing_Throws()
        {
            var act = () => PublicApiBaselineHelpers.GetReport(AssemblyPath, "Nothing.Matches.*");

            act.Should().Throw<InvalidOperationException>().WithMessage("*No public types*Nothing.Matches.*");
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_GetReport_FilterWithAnEmptyEntry_Throws()
        {
            var act = () => PublicApiBaselineHelpers.GetReport(AssemblyPath, "CloudNimble.*,,Other.*");

            act.Should().Throw<ArgumentException>().WithMessage("*empty entry*");
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_GetReport_MissingAssembly_Throws()
        {
            var act = () => PublicApiBaselineHelpers.GetReport(Path.Combine(AppContext.BaseDirectory, "Azkaban.dll"), PublicApiBaselineHelpers.AllTypesFilter);

            act.Should().Throw<FileNotFoundException>();
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_ReadBaseline_Missing_ThrowsWithTheRegenerationCommand()
        {
            var act = () => PublicApiBaselineHelpers.ReadBaseline(_projectPath, "net10.0", "MyLib.dll");

            act.Should().Throw<FileNotFoundException>().WithMessage("*dotnet test -p:BreakdanceGenerate=true*");
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_WriteBaseline_RoundTripsThroughReadBaseline()
        {
            var baselinePath = PublicApiBaselineHelpers.WriteBaseline(_projectPath, "net10.0", AssemblyFileName, PublicApiBaselineHelpers.AllTypesFilter);

            baselinePath.Should().Be(PublicApiBaselineHelpers.GetBaselinePath(_projectPath, "net10.0", AssemblyFileName));
            PublicApiBaselineHelpers.ReadBaseline(_projectPath, "net10.0", AssemblyFileName)
                .Should().Be(PublicApiBaselineHelpers.GetReport(AssemblyPath, PublicApiBaselineHelpers.AllTypesFilter));
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_ReadBaseline_NormalizesLineEndings()
        {
            var baselinePath = PublicApiBaselineHelpers.GetBaselinePath(_projectPath, "net10.0", "MyLib.dll");
            Directory.CreateDirectory(Path.GetDirectoryName(baselinePath)!);
            File.WriteAllText(baselinePath, "line one\r\nline two\r\n");

            PublicApiBaselineHelpers.ReadBaseline(_projectPath, "net10.0", "MyLib.dll").Should().Be("line one\nline two\n");
        }

        [TestMethod]
        [DataRow(null, DisplayName = "null")]
        [DataRow("", DisplayName = "empty")]
        [DataRow(" \r\n", DisplayName = "white space")]
        public void PublicApiBaselineHelpers_WriteReport_WithoutAReport_ThrowsAndWritesNothing(string report)
        {
            var act = () => PublicApiBaselineHelpers.WriteReport(_projectPath, "net10.0", "MyLib.dll", report);

            act.Should().Throw<InvalidOperationException>()
                .WithMessage("No Public API report was written for 'MyLib.dll' at compile time. Either the project does not reference it " +
                    "(the build warns with BREAK3001) or its filter selects no public type (BREAK3002).");
            Directory.Exists(_projectPath).Should().BeFalse();
        }

        [TestMethod]
        public void PublicApiBaselineHelpers_WriteReport_WritesTheReportWithNormalizedLineEndings()
        {
            var baselinePath = PublicApiBaselineHelpers.WriteReport(_projectPath, "net10.0", "MyLib.dll", "line one\r\nline two\r");

            baselinePath.Should().Be(PublicApiBaselineHelpers.GetBaselinePath(_projectPath, "net10.0", "MyLib.dll"));
            File.ReadAllText(baselinePath).Should().Be("line one\nline two\n");
        }

        #endregion

    }

}
