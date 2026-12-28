using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Evaluates a project that imports Breakdance.Assemblies' <c>buildTransitive</c> props and targets from this repository,
    /// to verify the properties, items, and targets every package consumer receives.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BuildTransitiveTargetsTests
    {

        #region Fields

        private ProjectCollection _projectCollection = null!;
        private BreakdanceTestProject _testProject = null!;

        #endregion

        #region Public Methods

        [TestInitialize]
        public void TestInitialize()
        {
            _testProject = new BreakdanceTestProject();
            _projectCollection = new ProjectCollection();
        }

        [TestCleanup]
        public void TestCleanup()
        {
            _projectCollection.UnloadAllProjects();
            _projectCollection.Dispose();
            _testProject.Dispose();
        }

        [TestMethod]
        public void BuildTransitiveProps_ExposesGeneratorInputsToTheCompiler()
        {
            var project = LoadProject(string.Empty);

            project.GetItems("CompilerVisibleProperty").Select(item => item.EvaluatedInclude)
                .Should().BeEquivalentTo(
                    "BreakdanceDefaultTargetFramework",
                    "BreakdanceEnabled",
                    "BreakdanceOriginalStartupObject",
                    "BreakdanceTargetFrameworks",
                    "IsTestingPlatformApplication",
                    "RootNamespace",
                    "TargetFramework");
        }

        [TestMethod]
        public void BuildTransitiveProps_ExposesThePublicApiMetadataToTheCompiler()
        {
            var project = LoadProject(string.Empty);

            project.GetItems("CompilerVisibleItemMetadata")
                .Select(item => $"{item.EvaluatedInclude}.{item.GetMetadataValue("MetadataName")}")
                .Should().BeEquivalentTo("AdditionalFiles.BreakdancePublicApi");
        }

        [TestMethod]
        public void BuildTransitiveTargets_CopiesBaselinesToTheOutputDirectory()
        {
            var project = LoadProject(string.Empty, """<None Include="Baselines\net10.0\MyLib.txt" /><None Include="Other\Notes.txt" />""");

            // MSBuild writes item paths with this platform's separator.
            project.GetItems("None").ToDictionary(item => item.EvaluatedInclude, item => item.GetMetadataValue("CopyToOutputDirectory"))
                .Should().BeEquivalentTo(new Dictionary<string, string>
                {
                    [Path.Combine("Baselines", "net10.0", "MyLib.txt")] = "PreserveNewest",
                    [Path.Combine("Other", "Notes.txt")] = string.Empty,
                });
        }

        [TestMethod]
        public void BreakdanceCollectPublicApiReferences_PassesMarkedReferencesToTheGenerator()
        {
            var project = LoadProject(string.Empty, """
                <ReferencePath Include="C:\Refs\Marked.dll" BreakdancePublicApi="MyLib.Models.*,MyLib.Widget" />
                <ReferencePath Include="C:\Refs\Unmarked.dll" />
                """);

            project.Build("BreakdanceCollectPublicApiReferences", null).Should().BeTrue();

            project.GetItems("AdditionalFiles").Should().ContainSingle()
                .Which.Should().Match<ProjectItemInstance>(item =>
                    item.EvaluatedInclude == @"C:\Refs\Marked.dll".Replace('\\', Path.DirectorySeparatorChar) && item.GetMetadataValue("BreakdancePublicApi") == "MyLib.Models.*,MyLib.Widget");
        }

        [TestMethod]
        public void BreakdanceCollectPublicApiReferences_TurnsSemicolonsIntoCommas_SoTheCompilerSeesTheWholeFilter()
        {
            // The compiler reads AdditionalFiles metadata from a generated .editorconfig, where ';' starts a comment.
            var project = LoadProject(string.Empty, """<ReferencePath Include="C:\Refs\Marked.dll" BreakdancePublicApi="MyLib.Models.*;MyLib.Widget" />""");

            project.Build("BreakdanceCollectPublicApiReferences", null).Should().BeTrue();

            project.GetItems("AdditionalFiles").Should().ContainSingle()
                .Which.GetMetadataValue("BreakdancePublicApi").Should().Be("MyLib.Models.*,MyLib.Widget");
        }

        [TestMethod]
        [DataRow("""<ReferencePath Include="C:\Refs\Marked.dll" BreakdancePublicApi="Assembly" /><ReferencePath Include="C:\Refs\TUnit.Core.dll" />""", "DEBUG;BREAKDANCE_TUNIT;BREAKDANCE_PUBLICAPI_TUNIT")]
        [DataRow("""<ReferencePath Include="C:\Refs\Marked.dll" BreakdancePublicApi="Assembly" />""", "DEBUG")]
        [DataRow("""<ReferencePath Include="C:\Refs\Marked.dll" /><ReferencePath Include="C:\Refs\TUnit.Core.dll" />""", "DEBUG;BREAKDANCE_TUNIT")]
        public void BreakdanceCollectPublicApiReferences_DefinesTheTUnitSymbolsForTUnitProjects(string itemXml, string expected)
        {
            var project = LoadProject("<DefineConstants>DEBUG</DefineConstants>", itemXml);

            project.Build("BreakdanceCollectPublicApiReferences", null).Should().BeTrue();

            project.GetPropertyValue("DefineConstants").Should().Be(expected);
        }

        [TestMethod]
        [DataRow("<TargetFrameworks>net48;net10.0;net11.0</TargetFrameworks>", "net48,net10.0,net11.0")]
        [DataRow("<TargetFramework>net10.0</TargetFramework>", "")]
        public void BuildTransitiveTargets_TargetFrameworks_ReachTheCompilerWithoutSemicolons(string propertyXml, string expected)
        {
            // The compiler reads properties from a generated .editorconfig, where ';' starts a comment.
            var project = LoadProject(propertyXml);

            project.GetPropertyValue("BreakdanceTargetFrameworks").Should().Be(expected);
        }

        [TestMethod]
        [DataRow("<BundledNETCoreAppTargetFrameworkVersion>10.0</BundledNETCoreAppTargetFrameworkVersion>", "net10.0")]
        [DataRow("<BundledNETCoreAppTargetFrameworkVersion>11.0</BundledNETCoreAppTargetFrameworkVersion>", "net11.0")]
        [DataRow("<BundledNETCoreAppTargetFrameworkVersion>11.0</BundledNETCoreAppTargetFrameworkVersion><BreakdanceDefaultTargetFramework>net48</BreakdanceDefaultTargetFramework>", "net48")]
        [DataRow("", "")]
        public void BuildTransitiveTargets_DefaultTargetFramework_FollowsTheSdkUnlessSet(string propertyXml, string expected)
        {
            var project = LoadProject(propertyXml);

            project.GetPropertyValue("BreakdanceDefaultTargetFramework")
                .Should().Be(expected, "the default TFM is the SDK's own, and a project can choose another");
        }

        [TestMethod]
        [DataRow("<TargetFrameworks>net10.0;net11.0</TargetFrameworks><BreakdanceDefaultTargetFramework>net48</BreakdanceDefaultTargetFramework>", "net48", "net10.0, net11.0")]
        [DataRow("<TargetFramework>net10.0</TargetFramework><BreakdanceDefaultTargetFramework>net11.0</BreakdanceDefaultTargetFramework>", "net11.0", "net10.0")]
        [DataRow("<TargetFrameworks>net10.0;net11.0</TargetFrameworks><BreakdanceDefaultTargetFramework>NET11.0</BreakdanceDefaultTargetFramework>", null, null)]
        [DataRow("<TargetFrameworks>\n  net10.0;\n  net11.0\n</TargetFrameworks><BreakdanceDefaultTargetFramework>net11.0</BreakdanceDefaultTargetFramework>", null, null)]
        [DataRow("<TargetFrameworks>net10.0;net11.0</TargetFrameworks><BundledNETCoreAppTargetFrameworkVersion>12.0</BundledNETCoreAppTargetFrameworkVersion>", null, null)]
        public void BreakdanceCheckDefaultTargetFramework_WarnsOnlyForAChosenTargetFrameworkTheProjectDoesNotBuild(string propertyXml, string expectedDefault, string expectedList)
        {
            // A real build runs the check in each target framework's build; one is enough here.
            var project = LoadProject($"{propertyXml}<TargetFramework Condition=\"'$(TargetFramework)' == ''\">net10.0</TargetFramework>");
            var logger = new WarningCollectingLogger();

            project.Build(["BreakdanceCheckDefaultTargetFramework"], [logger]).Should().BeTrue();

            var expected = expectedDefault is null
                ? []
                : new[] { $"BreakdanceDefaultTargetFramework is '{expectedDefault}', which Evaluation does not build. Set BreakdanceDefaultTargetFramework to one of its target frameworks: {expectedList}." };
            logger.Warnings.Where(warning => warning.Code == "BREAK0300").Select(warning => warning.Message)
                .Should().BeEquivalentTo(expected, "the SDK's own default may fall back silently; only a value the developer chose is wrong");
        }

        [TestMethod]
        [DataRow("", false)]
        [DataRow("<BreakdanceGenerate>true</BreakdanceGenerate>", true)]
        public void BuildTransitiveTargets_TestingPlatform_RegistersTheHookAndMapsTheGenerateProperty(string propertyXml, bool generate)
        {
            var project = LoadProject($"<IsTestingPlatformApplication>true</IsTestingPlatformApplication>{propertyXml}");

            project.GetItems("TestingPlatformBuilderHook").Should().ContainSingle()
                .Which.GetMetadataValue("TypeFullName").Should().Be("CloudNimble.Breakdance.Assemblies.BreakdanceForMtp");

            var arguments = project.GetPropertyValue("TestingPlatformCommandLineArguments");
            if (generate)
            {
                arguments.Should().Contain("--breakdance-generate")
                    .And.Contain("--ignore-exit-code 8");
                arguments.Should().NotContain("--treenode-filter", "the filter is added only when a TUnit package is referenced");
                arguments.Should().NotContain("--filter", "the MSTest filter is added only when an MSTest package is referenced");
            }
            else
            {
                arguments.Should().NotContain("--breakdance-generate");
            }
        }

        [TestMethod]
        public void BuildTransitiveTargets_TestingPlatform_KeepsTheProjectsOwnIgnoreExitCode()
        {
            // Microsoft.Testing.Platform rejects a second --ignore-exit-code (exit code 5).
            var project = LoadProject(
                "<IsTestingPlatformApplication>true</IsTestingPlatformApplication><BreakdanceGenerate>true</BreakdanceGenerate>" +
                "<TestingPlatformCommandLineArguments>--ignore-exit-code 8</TestingPlatformCommandLineArguments>");

            var arguments = project.GetPropertyValue("TestingPlatformCommandLineArguments");

            arguments.Should().Contain("--breakdance-generate");
            arguments.Split("--ignore-exit-code").Should().HaveCount(2, "the argument must appear exactly once");
        }

        [TestMethod]
        public void BuildTransitiveTargets_VSTest_RegistersNoTestingPlatformHook()
        {
            var project = LoadProject("<IsTestProject>true</IsTestProject>");

            project.GetItems("TestingPlatformBuilderHook").Should().BeEmpty();
        }

        [TestMethod]
        [DataRow("<IsTestProject>true</IsTestProject>", true)]
        [DataRow("<IsTestProject>true</IsTestProject><BreakdanceEntryPoint>false</BreakdanceEntryPoint>", false)]
        [DataRow("<IsTestProject>true</IsTestProject><IsTestingPlatformApplication>true</IsTestingPlatformApplication>", false)]
        [DataRow("", false)]
        public void BreakdanceResolveEnabled_TakesOverTheEntryPointOfVSTestProjectsOnly(string propertyXml, bool expected)
        {
            var project = LoadProject($"<OutputType>Library</OutputType>{propertyXml}");

            project.Build("BreakdanceResolveEnabled", null).Should().BeTrue();

            project.GetPropertyValue("BreakdanceEnabled").Should().Be(expected ? "true" : string.Empty);
            project.GetPropertyValue("OutputType").Should().Be(expected ? "Exe" : "Library");
            project.GetPropertyValue("StartupObject").Should().Be(expected ? "CloudNimble.Breakdance.Assemblies.BreakdanceEntryPoint" : string.Empty);
        }

        [TestMethod]
        public void BreakdanceResolveEnabled_CapturesTheProjectsOwnStartupObject()
        {
            var project = LoadProject("<IsTestProject>true</IsTestProject><StartupObject>MyTests.Program</StartupObject>");

            project.Build("BreakdanceResolveEnabled", null).Should().BeTrue();

            project.GetPropertyValue("BreakdanceOriginalStartupObject").Should().Be("MyTests.Program");
            project.GetPropertyValue("StartupObject").Should().Be("CloudNimble.Breakdance.Assemblies.BreakdanceEntryPoint");
        }

        [TestMethod]
        [DataRow("", "", false)]
        [DataRow("", "Breakdance.Generate=true", true)]
        [DataRow("", "MSTest.MapInconclusiveToFailed=True;Breakdance.Generate=true", true)]
        [DataRow("", "MSTest.MapInconclusiveToFailed=True; Breakdance.Generate=true ", true)]
        [DataRow("", "Breakdance.Generate=false", false)]
        [DataRow("", "Breakdance.Generate=trueish", false)]
        [DataRow("", "Other.Breakdance.Generate=true", false)]
        [DataRow("<BreakdanceGenerate>true</BreakdanceGenerate>", "", true)]
        public void BreakdanceGenerateBaselines_DetectsTheGenerateRequest(string propertyXml, string runSettings, bool expected)
        {
            // VSTestNoBuild keeps the target from calling BuildProject on this evaluation-only project.
            var project = LoadProject(
                "<IsTestProject>true</IsTestProject><TargetFramework>net10.0</TargetFramework><VSTestNoBuild>true</VSTestNoBuild>" +
                $"<VSTestCLIRunSettings>{runSettings}</VSTestCLIRunSettings>{propertyXml}");

            var logger = new WarningCollectingLogger();

            project.Build(["BreakdanceGenerateBaselines"], [logger]).Should().BeTrue();

            project.GetPropertyValue("_BreakdanceGenerateRequested").Should().Be(expected ? "true" : string.Empty);
            if (expected)
            {
                project.GetPropertyValue("VSTestTestCaseFilter").Should().BeEmpty("a VSTest generate run writes baselines and then runs the project's tests");
            }

            logger.Warnings.Should().BeEmpty("wrapper tests do not need the VSTest entry point");
        }

        [TestMethod]
        public void BuildTransitiveTargets_VSTest_ExcludesGenerateWrappersByDefault()
        {
            var project = LoadProject("<IsTestProject>true</IsTestProject>");

            project.GetPropertyValue("VSTestTestCaseFilter").Should().Be("FullyQualifiedName!~__BreakdanceGenerate_");
        }

        [TestMethod]
        public void BuildTransitiveTargets_VSTest_RunsEveryTestWhenGenerating()
        {
            var project = LoadProject("<IsTestProject>true</IsTestProject><BreakdanceGenerate>true</BreakdanceGenerate>");

            project.GetPropertyValue("VSTestTestCaseFilter").Should().BeEmpty("a VSTest generate run writes baselines and then runs the project's tests");
        }

        [TestMethod]
        [DataRow("<EnableTUnitSourceGeneration>true</EnableTUnitSourceGeneration>", true)]
        [DataRow("<EnableTUnitSourceGeneration>false</EnableTUnitSourceGeneration>", true)]
        [DataRow("", false)]
        public void BuildTransitiveTargets_TestingPlatform_AddsReflectionOnlyForTUnit(string propertyXml, bool expected)
        {
            var project = LoadProject(
                $"<IsTestingPlatformApplication>true</IsTestingPlatformApplication><BreakdanceGenerate>true</BreakdanceGenerate>{propertyXml}");

            var arguments = project.GetPropertyValue("TestingPlatformCommandLineArguments");
            if (expected)
            {
                arguments.Should().Contain("--reflection").And.Contain("--treenode-filter /**/__BreakdanceGenerate_*");
            }
            else
            {
                arguments.Should().NotContain("--reflection").And.NotContain("--treenode-filter");
            }
        }

        [TestMethod]
        public void BuildTransitiveTargets_TestingPlatform_AddsTheMSTestFilterWhenTheMSTestRunnerIsEnabled()
        {
            var project = LoadProject(
                "<IsTestingPlatformApplication>true</IsTestingPlatformApplication><BreakdanceGenerate>true</BreakdanceGenerate>" +
                "<EnableMSTestRunner>true</EnableMSTestRunner>");

            var arguments = project.GetPropertyValue("TestingPlatformCommandLineArguments");

            arguments.Should().Contain("--filter FullyQualifiedName~__BreakdanceGenerate_");
            arguments.Should().NotContain("--treenode-filter");
        }

        [TestMethod]
        public void BuildTransitiveTargets_TestingPlatform_AddsTheMSTestFilterBeforeIsTestingPlatformApplicationIsSet()
        {
            var project = LoadProject(
                "<BreakdanceGenerate>true</BreakdanceGenerate><EnableMSTestRunner>true</EnableMSTestRunner>");

            var arguments = project.GetPropertyValue("TestingPlatformCommandLineArguments");

            arguments.Should().Contain("--breakdance-generate")
                .And.Contain("--filter FullyQualifiedName~__BreakdanceGenerate_");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Writes and evaluates a project that imports the Breakdance props and targets from this repository.
        /// </summary>
        /// <param name="propertyXml">Property elements to set between the props and targets imports.</param>
        /// <param name="itemXml">Item elements to add between the props and targets imports.</param>
        /// <returns>The evaluated project instance.</returns>
        private ProjectInstance LoadProject(string propertyXml, string itemXml = "")
        {
            var projectFile = _testProject.WriteEvaluationProject(propertyXml, itemXml);
            return new Project(projectFile, null, null, _projectCollection).CreateProjectInstance();
        }

        #endregion

    }

}
