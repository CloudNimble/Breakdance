using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Extensions.MSTest2;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="BreakdanceRoslynTestBase"/> on Breakdance's own analyzers, code fix and generators, and on generators
    /// written to pass or fail each check.
    /// </summary>
    [TestClass]
    public class BreakdanceRoslynTestBaseTests : BreakdanceRoslynTestBase
    {

        #region Public Methods

        /// <summary>
        /// Adds MSTest, Breakdance.Assemblies and Breakdance.Extensions.MSTest2, which the code under test looks for.
        /// </summary>
        /// <returns>The shared framework and those assemblies.</returns>
        public override IEnumerable<MetadataReference> GetReferences()
        {
            Type[] libraries = [typeof(TestClassAttribute), typeof(TestContext), typeof(BreakdanceTestBase), typeof(BreakdanceMSTestBase)];
            return base.GetReferences().Concat(libraries.Select(type => type.Assembly.Location).Distinct().Select(path => MetadataReference.CreateFromFile(path)));
        }

        [TestMethod]
        public void RuntimeReferences_HoldTheSharedFrameworkOnly()
        {
            var names = RuntimeReferences.Select(reference => Path.GetFileNameWithoutExtension(reference.Display)).ToList();

            names.Should().Contain("System.Runtime").And.Contain("System.Collections");
            names.Should().NotContain(name => name.StartsWith("Microsoft.CodeAnalysis") || name.StartsWith("MSTest") || name.StartsWith("Microsoft.VisualStudio"));
        }

        [TestMethod]
        public async Task CreateAnalyzerTest_CompilesWithTheLatestLanguageVersion_SoBreak0400IsNotReported()
        {
            // A C# 14 extension block: it only compiles if the test uses the class's LanguageVersion.
            await CreateAnalyzerTest<BreakdanceLanguageVersionAnalyzer>("""
                public static class Numbers
                {
                    extension(int value)
                    {
                        public int Twice => value * 2;
                    }
                }
                """).RunAsync(CurrentTestContext.CancellationToken);
        }

        [TestMethod]
        public async Task CreateAnalyzerTest_WithAnOlderLanguageVersion_ReportsBreak0400()
        {
            var test = CreateAnalyzerTest<BreakdanceLanguageVersionAnalyzer>(
                "{|#0:namespace|} App { class C { } }",
                new DiagnosticResult("BREAK0400", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("12.0", 14));
            test.SetLanguageVersion(LanguageVersion.CSharp12);

            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        [TestMethod]
        public async Task CreateAnalyzerTest_WhenTheDiagnosticIsMissing_Fails()
        {
            var test = CreateAnalyzerTest<BreakdanceLanguageVersionAnalyzer>(
                "namespace App { class C { } }",
                new DiagnosticResult("BREAK0400", DiagnosticSeverity.Warning));

            await FluentActions.Awaiting(() => test.RunAsync(CurrentTestContext.CancellationToken)).Should().ThrowAsync<Exception>();
        }

        [TestMethod]
        public async Task CreateCodeFixTest_MovesClassesOffBreakdanceMSTestBase_AcrossFiles()
        {
            // Stands in for the generated CurrentTestContext, so the fixed code compiles.
            const string currentTestContext = """
                global using static CurrentTestContextStub;

                public static class CurrentTestContextStub
                {
                    public static Microsoft.VisualStudio.TestTools.UnitTesting.TestContext CurrentTestContext => null;
                }
                """;

            var test = CreateCodeFixTest<BreakdanceMSTestBaseAnalyzer, BreakdanceMSTestBaseCodeFixProvider>(
                """
                using CloudNimble.Breakdance.Extensions.MSTest2;
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                public class OrdersTests : {|#0:BreakdanceMSTestBase|}
                {
                    public void Read() => TestContext.WriteLine(this.TestContext.TestName + base.TestContext.TestName);
                }
                """,
                """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;

                public class OrdersTests : BreakdanceTestBase
                {
                    public void Read() => CurrentTestContext.WriteLine(CurrentTestContext.TestName + CurrentTestContext.TestName);
                }
                """,
                new DiagnosticResult("BREAK7001", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("OrdersTests"));

            test.TestState.Sources.Add("""
                using CloudNimble.Breakdance.Extensions.MSTest2;

                public class DerivedTests : OrdersTests
                {
                    public string Name() => TestContext.TestName;
                }
                """);
            test.FixedState.Sources.Add("""

                public class DerivedTests : OrdersTests
                {
                    public string Name() => CurrentTestContext.TestName;
                }
                """);
            test.TestState.Sources.Add(currentTestContext);
            test.FixedState.Sources.Add(currentTestContext);

            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        [TestMethod]
        public async Task CreateGeneratorTest_AddBuildProperty_GivesTheGeneratorEveryProperty()
        {
            var test = CreateGeneratorTest<BuildPropertyGenerator>("class A { }");
            test.TestState.AddBuildProperty("First", "one").AddBuildProperty("Second", "two");
            test.TestState.GeneratedSources.Add((typeof(BuildPropertyGenerator), BuildPropertyGenerator.HintName, BuildPropertyGenerator.Render("one,two")));

            await test.RunAsync(CurrentTestContext.CancellationToken);
        }

        [TestMethod]
        public async Task BuildProperties_WithCommentCharacters_ReachTheGeneratorTheSameWayOnBothPaths()
        {
            // The compiler reads a property only up to its first ';' or '#', which start a comment in the .editorconfig MSBuild writes.
            const string first = " one ; the rest is a comment";
            const string second = "two#also a comment";
            var expected = BuildPropertyGenerator.Render("one,two");

            var test = CreateGeneratorTest<BuildPropertyGenerator>("class A { }");
            test.TestState.AddBuildProperty("First", first).AddBuildProperty("Second", second);
            test.TestState.GeneratedSources.Add((typeof(BuildPropertyGenerator), BuildPropertyGenerator.HintName, expected));
            await test.RunAsync(CurrentTestContext.CancellationToken);

            RunGenerator(new BuildPropertyGenerator(), "class A { }", new Dictionary<string, string> { ["First"] = first, ["Second"] = second })
                .Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Be(expected);
        }

        [TestMethod]
        public void RunGenerator_ReturnsWhatBreakdancesGeneratorProduced()
        {
            var result = RunGenerator(new BreakdanceTestContextGenerator(), "class A { }");

            result.Results.Should().ContainSingle().Which.GeneratedSources.Select(source => source.HintName)
                .Should().Contain("BreakdanceTestContext.g.cs");
        }

        [TestMethod]
        public void RunGenerator_GivesTheGeneratorTheBuildProperties_AndRunsWithNoSource()
        {
            var result = RunGenerator(new BuildPropertyGenerator(), string.Empty, new Dictionary<string, string> { ["First"] = "one" });

            result.Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Be(BuildPropertyGenerator.Render("one,missing"));
        }

        [TestMethod]
        public void RunGenerator_WhenTheGeneratorThrows_ReportsTheException()
        {
            FluentActions.Invoking(() => RunGenerator(new ThrowingGenerator(), "class A { }"))
                .Should().Throw<InvalidOperationException>()
                .WithMessage($"*'{nameof(ThrowingGenerator)}' threw InvalidOperationException: {ThrowingGenerator.Message}")
                .WithInnerException<InvalidOperationException>().WithMessage(ThrowingGenerator.Message);
        }

        [TestMethod]
        public void VerifyGeneratorCaching_PassesForGeneratorsThatKeepOnlyValues()
        {
            const string source = "class A { } class B { void M() { } }";
            const string edited = "class A { } class B { void M() { int x = 1; } }";

            VerifyGeneratorCaching(new ClassNamesGenerator(), source, edited, [ClassNamesGenerator.NamesStep]);
            VerifyGeneratorCaching(new BreakdanceTestContextGenerator(), source, edited);
        }

        [TestMethod]
        public void VerifyGeneratorCaching_BreakdancePublicApiGenerator_ReusesItsReportWhenTheMarkedClassIsEdited()
        {
            // An edit inside the class that carries the attribute must not write the report or run the framework lookups again.
            VerifyGeneratorCaching(
                new BreakdancePublicApiGenerator(),
                "[CloudNimble.Breakdance.Assemblies.BreakdancePublicApi<CloudNimble.Breakdance.Assemblies.BreakdanceTestBase>] public class Marker { public void M() { } }",
                "[CloudNimble.Breakdance.Assemblies.BreakdancePublicApi<CloudNimble.Breakdance.Assemblies.BreakdanceTestBase>] public class Marker { public void M() { int x = 1; } }");
        }

        [TestMethod]
        public void VerifyGeneratorCaching_BreakdancePublicApiGenerator_WritesTheReportAgainWhenTheMarkingChanges()
        {
            // The control for the test above: a different filter changes the report, so the output must be recomputed.
            FluentActions.Invoking(() => VerifyGeneratorCaching(
                    new BreakdancePublicApiGenerator(),
                    "[CloudNimble.Breakdance.Assemblies.BreakdancePublicApi<CloudNimble.Breakdance.Assemblies.BreakdanceTestBase>] public class Marker { }",
                    "[CloudNimble.Breakdance.Assemblies.BreakdancePublicApi<CloudNimble.Breakdance.Assemblies.BreakdanceTestBase>(Filter = \"CloudNimble.Breakdance.Assemblies.Breakdance*\")] public class Marker { }"))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*output was Modified*");
        }

        [TestMethod]
        public void VerifyGeneratorCaching_FailsForAGeneratorThatCarriesTheCompilation()
        {
            FluentActions.Invoking(() => VerifyGeneratorCaching(new CompilationCarryingGenerator(), "class A { void M() { } }", "class A { void M() { int x = 1; } }", ["Compilation"]))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*'Compilation' output was Modified*");
        }

        [TestMethod]
        public void VerifyGeneratorCaching_WithNoTrackingNames_StillChecksEveryOutput()
        {
            FluentActions.Invoking(() => VerifyGeneratorCaching(new CompilationCarryingGenerator(), "class A { void M() { } }", "class A { void M() { int x = 1; } }"))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*output was Modified*");
        }

        [TestMethod]
        public void VerifyGeneratorCaching_FailsWhenTheEditChangesTheInput()
        {
            FluentActions.Invoking(() => VerifyGeneratorCaching(new ClassNamesGenerator(), "class A { }", "class A { } class B { }", [ClassNamesGenerator.NamesStep]))
                .Should().Throw<InvalidOperationException>()
                .WithMessage($"*'{ClassNamesGenerator.NamesStep}' output was Modified*");
        }

        [TestMethod]
        public void RunGenerator_GivesTheGeneratorTheAdditionalFiles()
        {
            var result = RunGenerator(new AdditionalFileNamesGenerator(), "class A { }", additionalFiles: new Dictionary<string, string>
            {
                [Path.Combine("Project", "b.txt")] = "two",
                [Path.Combine("Project", "a.txt")] = "one",
            });

            result.Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Be("// a.txt,b.txt");
        }

        [TestMethod]
        public void VerifyGeneratorCaching_WithAdditionalFiles_PassesWhenTheGeneratorDoesNotUseTheEditedText()
        {
            // Only a.txt's text changes, and the generator reads names only, so its name step must report Unchanged.
            VerifyGeneratorCaching(
                new AdditionalFileNamesGenerator(),
                "class A { }",
                "class A { void M() { } }",
                [AdditionalFileNamesGenerator.NamesStep],
                additionalFiles: new Dictionary<string, string> { ["a.txt"] = "one", ["b.txt"] = "same" },
                editedAdditionalFiles: new Dictionary<string, string> { ["a.txt"] = "two", ["b.txt"] = "same" });
        }

        [TestMethod]
        public void VerifyGeneratorCaching_WithAdditionalFiles_FailsWhenTheGeneratorReadsTheEditedText()
        {
            FluentActions.Invoking(() => VerifyGeneratorCaching(
                    new AdditionalFileContentsGenerator(),
                    "class A { }",
                    "class A { }",
                    [AdditionalFileContentsGenerator.ContentsStep],
                    additionalFiles: new Dictionary<string, string> { ["a.txt"] = "one" },
                    editedAdditionalFiles: new Dictionary<string, string> { ["a.txt"] = "two" }))
                .Should().Throw<InvalidOperationException>()
                .WithMessage($"*'{AdditionalFileContentsGenerator.ContentsStep}' output was Modified*");
        }

        [TestMethod]
        public void VerifyGeneratorCaching_WithAdditionalFiles_KeepsFilesCachedAcrossACodeEdit()
        {
            // Without editedAdditionalFiles the same instances stay in the driver, so even the generator that reads text is cached.
            VerifyGeneratorCaching(
                new AdditionalFileContentsGenerator(),
                "class A { }",
                "class A { void M() { } }",
                [AdditionalFileContentsGenerator.ContentsStep],
                additionalFiles: new Dictionary<string, string> { ["a.txt"] = "one" });
        }

        [TestMethod]
        public void VerifyGeneratorCaching_WithAdditionalFiles_FailsWhenAFileIsAdded()
        {
            FluentActions.Invoking(() => VerifyGeneratorCaching(
                    new AdditionalFileNamesGenerator(),
                    "class A { }",
                    "class A { }",
                    [AdditionalFileNamesGenerator.NamesStep],
                    additionalFiles: new Dictionary<string, string> { ["a.txt"] = "one" },
                    editedAdditionalFiles: new Dictionary<string, string> { ["a.txt"] = "one", ["b.txt"] = "new" }))
                .Should().Throw<InvalidOperationException>()
                .WithMessage($"*'{AdditionalFileNamesGenerator.NamesStep}' output was New*");
        }

        [TestMethod]
        public void VerifyGeneratorCaching_FailsForAStepThatDoesNotExist()
        {
            FluentActions.Invoking(() => VerifyGeneratorCaching(new ClassNamesGenerator(), "class A { }", "class A { void M() { } }", ["Missing"]))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*No step is named 'Missing'*");
        }

        #endregion

    }

}
