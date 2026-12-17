using System;
using System.IO;
using System.Linq;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Builds real test projects that mark a referenced library for a Public API test, with <c>BreakdancePublicApi</c> metadata
    /// or a <c>BreakdancePublicApi</c> attribute, for each supported test framework, and runs the generated test against a
    /// matching and a changed baseline.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class BreakdancePublicApiGeneratorTests
    {

        #region Fields

        /// <summary>
        /// The library whose Public API is verified.
        /// </summary>
        private const string LibrarySource = """
            namespace SampleLib
            {
                public class Widget
                {
                    public string Name { get; set; }
                }

                internal class Hidden
                {
                }
            }
            """;

        /// <summary>
        /// The MSTest packages of a VSTest project.
        /// </summary>
        private const string MSTestVSTestPackages = """<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.*" /><PackageReference Include="MSTest.TestAdapter" Version="4.*" /><PackageReference Include="MSTest.TestFramework" Version="4.*" />""";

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
        [DataRow("MSTest", """<PackageReference Include="MSTest" Version="4.*" />""", "<EnableMSTestRunner>true</EnableMSTestRunner>", false)]
        [DataRow("MSTest + FluentAssertions", """<PackageReference Include="MSTest" Version="4.*" /><PackageReference Include="FluentAssertions" Version="7.*" />""", "<EnableMSTestRunner>true</EnableMSTestRunner>", false)]
        [DataRow("NUnit", """<PackageReference Include="NUnit" Version="4.*" /><PackageReference Include="NUnit3TestAdapter" Version="6.*" />""", "<EnableNUnitRunner>true</EnableNUnitRunner>", false)]
        [DataRow("TUnit", """<PackageReference Include="TUnit" Version="1.*" />""", "", false)]
        [DataRow("TUnit + FluentAssertions", """<PackageReference Include="TUnit" Version="1.*" /><PackageReference Include="FluentAssertions" Version="7.*" />""", "", false)]
        [DataRow("TUnit (reflection mode)", """<PackageReference Include="TUnit" Version="1.*" />""", "<EnableTUnitSourceGeneration>false</EnableTUnitSourceGeneration>", false)]
        [DataRow("xUnit v3", """<PackageReference Include="xunit.v3.mtp-v2" Version="3.*" />""", "<UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner><IsTestingPlatformApplication>true</IsTestingPlatformApplication>", false)]
        [DataRow("xUnit v2", """<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.*" /><PackageReference Include="xunit" Version="2.*" /><PackageReference Include="xunit.runner.visualstudio" Version="3.*" />""", "", true)]
        public void GeneratedPublicApiTest_PassesOnTheBaselineAndFailsWhenItChanges(string framework, string packagesXml, string propertyXml, bool isVSTest)
        {
            VerifyGeneratedTest(framework, packagesXml, propertyXml, isVSTest, PublicApiOptIn.Metadata, "net10.0");
        }

        [TestMethod]
        [DataRow("MSTest", """<PackageReference Include="MSTest" Version="4.*" />""", "<EnableMSTestRunner>true</EnableMSTestRunner>", false)]
        [DataRow("TUnit", """<PackageReference Include="TUnit" Version="1.*" />""", "<DefineConstants>$(DefineConstants);BREAKDANCE_PUBLICAPI_TUNIT</DefineConstants>", false)]
        [DataRow("xUnit v3", """<PackageReference Include="xunit.v3.mtp-v2" Version="3.*" />""", "<UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner><IsTestingPlatformApplication>true</IsTestingPlatformApplication>", false)]
        public void GeneratedPublicApiTest_FromTheGenericAttribute_PassesOnTheBaselineAndFailsWhenItChanges(string framework, string packagesXml, string propertyXml, bool isVSTest)
        {
            VerifyGeneratedTest(framework, packagesXml, propertyXml, isVSTest, PublicApiOptIn.GenericAttribute, "net10.0");
        }

        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public void GeneratedPublicApiTest_FromTheNonGenericAttributeOnNet48_PassesOnTheBaselineAndFailsWhenItChanges()
        {
            VerifyGeneratedTest("MSTest (VSTest, net48)", MSTestVSTestPackages, string.Empty, true, PublicApiOptIn.NonGenericAttribute, "net48");
        }

        [TestMethod]
        public void GenerateBaselines_WithASemicolonInTheFilter_UsesEveryEntry()
        {
            // Without the targets' ';' to ',' conversion the compiler would see only 'SampleLib.Nope', select nothing, and write no baseline.
            var (exitCode, output) = TryBuildConsumer("<EnableMSTestRunner>true</EnableMSTestRunner>", """<PackageReference Include="MSTest" Version="4.*" />""", "SampleLib.Nope;SampleLib.Widget");
            exitCode.Should().Be(0, output);

            var (generateExitCode, generateOutput) = _testProject.GenerateViaTest("net10.0", useTestingPlatform: true);

            generateExitCode.Should().Be(0, generateOutput);
            File.ReadAllText(Path.Combine(_testProject.Directory, "Baselines", "net10.0", "SampleLib.txt")).Should().Contain("public class SampleLib.Widget");
        }

        [TestMethod]
        public void Build_WithAMarkedReferenceAndNoTestFramework_ReportsBreak0200()
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty, string.Empty, "Assembly");

            exitCode.Should().Be(0, output);
            output.Should().Contain("warning BREAK0200: No Public API test was generated for SampleLib.dll, because the project references no supported test framework. Reference one of MSTest, NUnit, TUnit, xUnit.");
        }

        [TestMethod]
        public void Build_WithAMarkedReferenceAndTwoTestFrameworks_ReportsBreak0201()
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty,
                """<PackageReference Include="MSTest.TestFramework" Version="4.*" /><PackageReference Include="NUnit" Version="4.*" />""", "Assembly");

            exitCode.Should().Be(0, output);
            output.Should().Contain("warning BREAK0201: No Public API test was generated for SampleLib.dll, because the project references more than one test framework (MSTest, NUnit). Reference a single test framework in this project.");
        }

        [TestMethod]
        [DataRow("SampleLib.*,,SampleLib.Widget", "it contains an empty entry")]
        [DataRow("Sample Lib.*", "the entry 'Sample Lib.*' contains ' ', which cannot appear in a type name")]
        public void Build_WithAnInvalidFilter_ReportsBreak3000(string filter, string problem)
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty, """<PackageReference Include="MSTest.TestFramework" Version="4.*" />""", filter);

            exitCode.Should().NotBe(0, output);
            output.Should().Contain($"error BREAK3000: The BreakdancePublicApi value '{filter}' for SampleLib.dll is not valid: {problem}. Use 'Assembly' for every public type, otherwise comma-separated full type names where '*' matches any characters.");
        }

        [TestMethod]
        public void Build_WithAnEmptyMetadataValue_TreatsTheReferenceAsUnmarked()
        {
            // MSBuild cannot tell BreakdancePublicApi="" from no metadata at all, so an empty value marks nothing (user decision).
            var (exitCode, output) = TryBuildConsumer("<EnableMSTestRunner>true</EnableMSTestRunner>", """<PackageReference Include="MSTest" Version="4.*" />""", string.Empty);

            exitCode.Should().Be(0, output);
            output.Should().NotContain("BREAK3");
            Directory.EnumerateFiles(Path.Combine(_testProject.Directory, "obj"), "*PublicApi*", SearchOption.AllDirectories).Should().BeEmpty();
        }

        [TestMethod]
        public void Build_WithAFilterThatSelectsNoType_ReportsBreak3002_AndTheGeneratedTestSaysWhy()
        {
            var (exitCode, output) = TryBuildConsumer("<EnableMSTestRunner>true</EnableMSTestRunner>", """<PackageReference Include="MSTest" Version="4.*" />""", "SampleLib.Missing*");

            exitCode.Should().Be(0, output);
            output.Should().Contain("warning BREAK3002: The BreakdancePublicApi value 'SampleLib.Missing*' selects no public type of SampleLib.dll, so its Public API test can only fail. Change the value to match the full name of at least one public type.")
                .And.NotContain("BREAK3001");

            var (testExitCode, testOutput) = RunTests(isVSTest: false, "net10.0");
            testExitCode.Should().NotBe(0, testOutput);
            testOutput.Should().Contain("No Public API report was written for SampleLib.dll").And.Contain("BREAK3002");
        }

        [TestMethod]
        public void GenerateBaselines_WithTheMetadataOnAPlainReference_GeneratesAPassingTest()
        {
            // Breakdance collects marked ReferencePath items, which a <Reference> with a HintPath produces as well as a ProjectReference.
            var library = _testProject.WriteLibraryProject("SampleLib", LibrarySource);
            var (libraryExitCode, libraryOutput) = _testProject.RunDotNet($"build \"{library}\" -c {BreakdanceTestProject.Configuration}");
            libraryExitCode.Should().Be(0, libraryOutput);

            _testProject.WriteSdkProject("<TargetFramework>net10.0</TargetFramework><EnableMSTestRunner>true</EnableMSTestRunner>", GetConsumerSource(PublicApiOptIn.Metadata, "Assembly"), $"""
                <Compile Remove="SampleLib/**" />
                <None Remove="SampleLib/**" />
                <Reference Include="SampleLib" BreakdancePublicApi="Assembly">
                    <HintPath>{Path.Combine("SampleLib", BreakdanceTestProject.OutputPath("net10.0", "SampleLib.dll"))}</HintPath>
                </Reference>
                {BreakdanceTestProject.TestingPlatformReference}
                <PackageReference Include="MSTest" Version="4.*" />
                """);

            var (buildExitCode, buildOutput) = _testProject.Build();
            buildExitCode.Should().Be(0, buildOutput);
            buildOutput.Should().NotContain("BREAK3");

            var (generateExitCode, generateOutput) = _testProject.GenerateViaTest("net10.0", useTestingPlatform: true);
            generateExitCode.Should().Be(0, generateOutput);
            generateOutput.Should().Contain("[Breakdance] Baseline generation succeeded", generateOutput);
            File.ReadAllText(Path.Combine(_testProject.Directory, "Baselines", "net10.0", "SampleLib.txt")).Should().Contain("SampleLib.dll").And.Contain("Widget");

            var (rebuildExitCode, rebuildOutput) = _testProject.Build();
            rebuildExitCode.Should().Be(0, rebuildOutput);
            var (testExitCode, testOutput) = RunTests(isVSTest: false, "net10.0");
            testExitCode.Should().Be(0, testOutput);
        }

        [TestMethod]
        public void Build_WithAnInvalidAttributeFilter_ReportsBreak3000AtTheAttribute()
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty, """<PackageReference Include="MSTest.TestFramework" Version="4.*" />""", "Sample Lib.*", PublicApiOptIn.GenericAttribute);

            exitCode.Should().NotBe(0, output);
            output.Should().Contain("Generators.cs(3,6): error BREAK3000: The BreakdancePublicApi value 'Sample Lib.*' for SampleLib.dll is not valid",
                "the attribute's filter is reported where the attribute is written");
        }

        [TestMethod]
        public void Build_WithTheGenericAttributeOnNet48_ReportsBreak3100()
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty, MSTestVSTestPackages, "Assembly", PublicApiOptIn.GenericAttribute, "net48");

            exitCode.Should().Be(0, output);
            output.Should().Contain("Generators.cs(3,6): warning BREAK3100: The project targets net48, where [BreakdancePublicApi<Widget>] on a test class keeps MSTest from discovering any test in the assembly. Use [BreakdancePublicApi(typeof(Widget))].");
        }

        [TestMethod]
        public void Build_WithTheGenericAttributeWhenAnotherTargetIsNet48_ReportsBreak3100()
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty, MSTestVSTestPackages, "Assembly", PublicApiOptIn.GenericAttribute, "net48;net10.0");

            exitCode.Should().Be(0, output);

            // MSBuild repeats warnings in its summary, so only the lines before it are counted: one per target framework.
            var buildLines = output.Substring(0, output.IndexOf("Build succeeded.", StringComparison.Ordinal));
            buildLines.Split("warning BREAK3100: The project targets net48").Length.Should().Be(3,
                "the net10.0 build warns too, because the same code also compiles for net48");
        }

        [TestMethod]
        public void Build_WithTheNonGenericAttributeAndNoNet48Target_ReportsBreak3101()
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty, MSTestVSTestPackages, "Assembly", PublicApiOptIn.NonGenericAttribute);

            exitCode.Should().Be(0, output);
            output.Should().Contain("Generators.cs(3,6): warning BREAK3101: The project does not target .NET Framework, which is the only reason for [BreakdancePublicApi(typeof(Widget))]. Use [BreakdancePublicApi<Widget>].");
        }

        [TestMethod]
        [DataRow(PublicApiOptIn.GenericAttribute, "net10.0")]
        [DataRow(PublicApiOptIn.NonGenericAttribute, "net48;net10.0")]
        public void Build_WithTheAttributeThatSuitsTheTargets_ReportsNeitherBreak3100NorBreak3101(PublicApiOptIn optIn, string targetFrameworks)
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty, MSTestVSTestPackages, "Assembly", optIn, targetFrameworks);

            exitCode.Should().Be(0, output);
            output.Should().NotContain("BREAK3100").And.NotContain("BREAK3101");
        }

        [TestMethod]
        public void Build_WithTUnitAndOnlyTheAttribute_ReportsBreak0202()
        {
            var (exitCode, output) = TryBuildConsumer(string.Empty, """<PackageReference Include="TUnit" Version="1.*" />""", "Assembly", PublicApiOptIn.GenericAttribute);

            exitCode.Should().Be(0, output);
            output.Should().Contain("warning BREAK0202: No Public API test was generated for SampleLib.dll, because TUnit discovers it only when BREAKDANCE_PUBLICAPI_TUNIT is defined. Add <DefineConstants>$(DefineConstants);BREAKDANCE_PUBLICAPI_TUNIT</DefineConstants> to the project file.");
        }

        [TestMethod]
        public void Build_WithTheAttributeOnATypeOfTheTestProject_ReportsBreak3001_AndTheGeneratedTestSaysWhy()
        {
            _testProject.WriteSdkProject("<TargetFramework>net10.0</TargetFramework><EnableMSTestRunner>true</EnableMSTestRunner>", """
                namespace Consumer
                {
                    [CloudNimble.Breakdance.Assemblies.BreakdancePublicApi<Consumer.PublicApiMarker>]
                    public class PublicApiMarker
                    {
                    }
                }
                """, $"""
                {BreakdanceTestProject.TestingPlatformReference}
                <PackageReference Include="MSTest" Version="4.*" />
                """);

            var (exitCode, output) = _testProject.Build();

            exitCode.Should().Be(0, output);
            output.Should().Contain("warning BREAK3001: The Public API of Consumer.dll cannot be read, because the project does not reference that assembly. Reference the assembly that declares the marked type.");

            var (testExitCode, testOutput) = RunTests(isVSTest: false, "net10.0");
            testExitCode.Should().NotBe(0, testOutput);
            testOutput.Should().Contain("No Public API report was written for Consumer.dll").And.Contain("BREAK3001");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Writes and builds the library and the consumer test project, failing the test when the build fails.
        /// </summary>
        /// <param name="propertyXml">Property elements to set in the consumer.</param>
        /// <param name="packagesXml">The consumer's test framework <c>PackageReference</c> items.</param>
        /// <param name="optIn">How the consumer marks the library.</param>
        /// <param name="targetFramework">The consumer's target framework.</param>
        private void BuildConsumer(string propertyXml, string packagesXml, PublicApiOptIn optIn, string targetFramework)
        {
            var (exitCode, output) = TryBuildConsumer(propertyXml, packagesXml, "Assembly", optIn, targetFramework);
            exitCode.Should().Be(0, output);
        }

        /// <summary>
        /// Gets the Microsoft.Testing.Platform arguments that select only generated wrapper tests for <paramref name="framework"/>.
        /// </summary>
        /// <param name="framework">The test framework's display name from the DataRow.</param>
        /// <returns>The extra arguments for <see cref="BreakdanceTestProject.GenerateViaTest"/>.</returns>
        private static string GenerateFilter(string framework)
        {
            if (framework.StartsWith("TUnit", StringComparison.Ordinal))
            {
                return "--treenode-filter /*/*/*/__BreakdanceGenerate_* --reflection";
            }

            if (framework.StartsWith("xUnit", StringComparison.Ordinal))
            {
                return "--filter-trait Category=Breakdance.Generate";
            }

            return $"--filter FullyQualifiedName~{BreakdanceGenerate.MethodPrefix}";
        }

        /// <summary>
        /// Builds the consumer's code: a class carrying the attribute that marks the library, or nothing for metadata.
        /// </summary>
        /// <param name="optIn">How the consumer marks the library.</param>
        /// <param name="filter">The <c>BreakdancePublicApi</c> value; left out of the attribute when it is <c>Assembly</c>, the default.</param>
        /// <returns>The C# source. The attribute is on line 3, column 6.</returns>
        private static string GetConsumerSource(PublicApiOptIn optIn, string filter)
        {
            var filterArgument = filter == PublicApiBaselineHelpers.AllTypesFilter ? string.Empty : $"Filter = \"{filter}\"";
            var attribute = optIn switch
            {
                PublicApiOptIn.GenericAttribute => $"[CloudNimble.Breakdance.Assemblies.BreakdancePublicApi<SampleLib.Widget>({filterArgument})]",
                PublicApiOptIn.NonGenericAttribute => $"[CloudNimble.Breakdance.Assemblies.BreakdancePublicApi(typeof(SampleLib.Widget){(filterArgument.Length == 0 ? string.Empty : ", " + filterArgument)})]",
                _ => "// Marked with ProjectReference metadata.",
            };

            return $$"""
                namespace Consumer
                {
                    {{attribute}}
                    public class PublicApiMarker
                    {
                    }
                }
                """;
        }

        /// <summary>
        /// Reads a generated file from the consumer's <c>obj</c> tree.
        /// </summary>
        /// <param name="hintName">The generator hint name.</param>
        /// <param name="targetFramework">The consumer's single target framework.</param>
        /// <returns>The generated C# source.</returns>
        private string ReadGeneratedFile(string hintName, string targetFramework)
        {
            var files = Directory.GetFiles(Path.Combine(_testProject.Directory, "obj", BreakdanceTestProject.Configuration, targetFramework), hintName, SearchOption.AllDirectories);
            files.Should().ContainSingle($"the generator emits {hintName}");
            return File.ReadAllText(files[0]);
        }

        /// <summary>
        /// Reads the generated Public API verification test for <paramref name="framework"/>.
        /// </summary>
        /// <param name="framework">The test framework's display name from the DataRow.</param>
        /// <param name="targetFramework">The consumer's single target framework.</param>
        /// <returns>The generated C# source.</returns>
        private string ReadGeneratedPublicApiTest(string framework, string targetFramework)
        {
            string hintName;
            if (framework.StartsWith("MSTest", StringComparison.Ordinal))
            {
                hintName = "BreakdancePublicApi.MSTest.g.cs";
            }
            else if (framework.StartsWith("NUnit", StringComparison.Ordinal))
            {
                hintName = "BreakdancePublicApi.NUnit.g.cs";
            }
            else if (framework.StartsWith("TUnit", StringComparison.Ordinal))
            {
                hintName = "BreakdancePublicApi.TUnit.g.cs";
            }
            else
            {
                hintName = "BreakdancePublicApi.XUnit.g.cs";
            }

            return ReadGeneratedFile(hintName, targetFramework);
        }

        /// <summary>
        /// Runs the consumer's tests: VSTest through <c>dotnet test</c>, Microsoft.Testing.Platform by starting the test application.
        /// </summary>
        /// <param name="isVSTest">Whether the consumer runs on VSTest.</param>
        /// <param name="targetFramework">The consumer's target framework.</param>
        /// <returns>The exit code and output.</returns>
        private (int ExitCode, string Output) RunTests(bool isVSTest, string targetFramework) => isVSTest
            ? _testProject.RunDotNet($"test --no-build -c {BreakdanceTestProject.Configuration} --logger \"console;verbosity=normal\"")
            : _testProject.RunDotNet($"\"{BreakdanceTestProject.OutputPath(targetFramework, "Consumer.dll")}\"");

        /// <summary>
        /// Writes and builds the library and the consumer test project.
        /// </summary>
        /// <param name="propertyXml">Property elements to set in the consumer.</param>
        /// <param name="packagesXml">The consumer's test framework <c>PackageReference</c> items.</param>
        /// <param name="filter">The <c>BreakdancePublicApi</c> value.</param>
        /// <param name="optIn">How the consumer marks the library.</param>
        /// <param name="targetFrameworks">The consumer's target frameworks, separated by semicolons.</param>
        /// <returns>The build's exit code and output.</returns>
        /// <remarks>When any target is .NET Framework, the library targets <c>netstandard2.0</c>.</remarks>
        private (int ExitCode, string Output) TryBuildConsumer(string propertyXml, string packagesXml, string filter, PublicApiOptIn optIn = PublicApiOptIn.Metadata, string targetFrameworks = "net10.0")
        {
            var frameworks = targetFrameworks.Split(';');
            var library = _testProject.WriteLibraryProject("SampleLib", LibrarySource, frameworks.Any(DefaultTargetFrameworkResolver.IsNetFramework) ? "netstandard2.0" : "net10.0");
            var targetFrameworksXml = frameworks.Length == 1 ? $"<TargetFramework>{targetFrameworks}</TargetFramework>" : $"<TargetFrameworks>{targetFrameworks}</TargetFrameworks>";
            var metadata = optIn == PublicApiOptIn.Metadata ? $" BreakdancePublicApi=\"{filter}\"" : string.Empty;

            _testProject.WriteSdkProject($"{targetFrameworksXml}{propertyXml}", GetConsumerSource(optIn, filter), $"""
                <Compile Remove="SampleLib/**" />
                <None Remove="SampleLib/**" />
                <ProjectReference Include="{library}"{metadata} />
                {BreakdanceTestProject.TestingPlatformReference}
                {packagesXml}
                """);

            return _testProject.Build();
        }

        /// <summary>
        /// Builds a consumer, generates the library's baseline, and checks that the generated test passes on it and fails when it changes.
        /// </summary>
        /// <param name="framework">The test framework's name, for failure messages.</param>
        /// <param name="packagesXml">The consumer's test framework <c>PackageReference</c> items.</param>
        /// <param name="propertyXml">Property elements to set in the consumer.</param>
        /// <param name="isVSTest">Whether the consumer runs on VSTest.</param>
        /// <param name="optIn">How the consumer marks the library.</param>
        /// <param name="targetFramework">The consumer's single target framework.</param>
        private void VerifyGeneratedTest(string framework, string packagesXml, string propertyXml, bool isVSTest, PublicApiOptIn optIn, string targetFramework)
        {
            BuildConsumer(propertyXml + "<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>", packagesXml, optIn, targetFramework);

            var generated = ReadGeneratedPublicApiTest(framework, targetFramework);
            generated.Should().Contain("BreakdanceBaselines_PublicApi").And.Contain("PublicApi_Current_MatchesBaseline");
            ReadGeneratedFile("BreakdancePublicApi.Generate.g.cs", targetFramework)
                .Should().Contain("Baselines_PublicApi").And.Contain("BreakdanceBaselines_PublicApi");
            ReadGeneratedFile("BreakdanceGenerate.Wrappers.g.cs", targetFramework)
                .Should().Contain("__BreakdanceGenerate_Baselines_PublicApi");
            if (framework.StartsWith("TUnit", StringComparison.Ordinal))
            {
                generated.Should().NotContain("namespace ", $"{framework} post-initialization output cannot read RootNamespace");
            }
            else
            {
                generated.Should().Contain("namespace Consumer", $"{framework} must put the test in the project's RootNamespace");
                if (packagesXml.Contains("FluentAssertions", StringComparison.Ordinal))
                {
                    generated.Should().Contain("const string Because", $"{framework} FluentAssertions uses Because")
                        .And.NotContain("const string Message", $"{framework} FluentAssertions does not use Message");
                }
                else if (framework.StartsWith("MSTest", StringComparison.Ordinal) || framework.StartsWith("NUnit", StringComparison.Ordinal))
                {
                    generated.Should().Contain("const string Message", $"{framework} uses Message")
                        .And.NotContain("const string Because", $"{framework} does not use Because");
                }
                else
                {
                    generated.Should().NotContain("const string Message").And.NotContain("const string Because");
                }
            }

            // A .NET Framework test application is an .exe (OutputType is Exe at evaluation) started directly; the others run on the dotnet host.
            var isNetFramework = DefaultTargetFrameworkResolver.IsNetFramework(targetFramework);
            var testApplication = BreakdanceTestProject.OutputPath(targetFramework, isNetFramework ? "Consumer.exe" : "Consumer.dll");
            var (generateExitCode, generateOutput) = isVSTest
                ? isNetFramework
                    ? _testProject.Run(Path.Combine(_testProject.Directory, testApplication), "--breakdance-generate")
                    : _testProject.RunDotNet($"\"{testApplication}\" --breakdance-generate")
                : _testProject.GenerateViaTest(targetFramework, useTestingPlatform: true, extraArguments: GenerateFilter(framework));
            generateExitCode.Should().Be(0, generateOutput);
            if (isVSTest)
            {
                generateOutput.Should().Contain("[Breakdance] OK   BreakdanceBaselines_PublicApi.Baselines_PublicApi", "the generator writes the baseline of each marked reference");
            }
            else if (!framework.StartsWith("TUnit", StringComparison.Ordinal))
            {
                generateOutput.Should().Contain("[Breakdance] Baseline generation succeeded", "Microsoft.Testing.Platform captures per-test console lines; the process-exit summary still reports success");
            }

            var baselinePath = Path.Combine(_testProject.Directory, "Baselines", targetFramework, "SampleLib.txt");
            File.ReadAllText(baselinePath).Should().Contain("SampleLib.dll").And.Contain("Widget").And.NotContain("Hidden").And.NotContain(_testProject.Directory,
                "the baseline must not depend on where the repository is checked out");

            // The rebuild copies the new baseline to the output directory, where the generated test reads it.
            var (buildExitCode, buildOutput) = _testProject.Build();
            buildExitCode.Should().Be(0, buildOutput);

            if (!isVSTest)
            {
                var (listExitCode, listOutput) = _testProject.RunDotNet($"\"{testApplication}\" --list-tests");
                listExitCode.Should().Be(0, listOutput);
                listOutput.Should().Contain("PublicApi_Current_MatchesBaseline", $"{framework} must discover the generated test");
            }

            // Microsoft.Testing.Platform exits with 8 when no test ran, so 0 also proves the generated test ran.
            var (passExitCode, passOutput) = RunTests(isVSTest, targetFramework);
            passExitCode.Should().Be(0, $"{framework}: the report matches the baseline.\n{passOutput}");
            if (isVSTest)
            {
                // VSTest exits with 0 even when no test ran; the normal-verbosity console logger names each test that passed.
                passOutput.Should().Contain("PublicApi_Current_MatchesBaseline", $"{framework} must run the generated test");
            }

            File.WriteAllText(Path.Combine(_testProject.Directory, BreakdanceTestProject.OutputPath(targetFramework, Path.Combine("Baselines", targetFramework, "SampleLib.txt"))), "a different public API");

            var (failExitCode, failOutput) = RunTests(isVSTest, targetFramework);
            failExitCode.Should().NotBe(0, $"{framework}: the report no longer matches the baseline.\n{failOutput}");
            failOutput.Should().Contain("PublicApi_Current_MatchesBaseline", "the failure names the generated test");
        }

        #endregion

    }

}
