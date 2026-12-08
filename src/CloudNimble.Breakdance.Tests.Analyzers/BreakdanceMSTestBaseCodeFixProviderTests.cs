using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Extensions.MSTest2;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies BREAK7001 and the code fix that moves a class from <c>BreakdanceMSTestBase</c> to <c>BreakdanceTestBase</c> and
    /// <c>CurrentTestContext</c>.
    /// </summary>
    [TestClass]
    public class BreakdanceMSTestBaseCodeFixProviderTests
    {

        #region Public Methods

        [TestMethod]
        public async Task Fix_ReplacesTheBaseClass_RewritesReadsInTheClassAndDerivedClasses_AndTheResultCompiles()
        {
            var project = CreateProject(
                ("OrdersTests.cs", """
                    using CloudNimble.Breakdance.Extensions.MSTest2;
                    using Microsoft.VisualStudio.TestTools.UnitTesting;

                    public class OrdersTests : BreakdanceMSTestBase
                    {
                        public void Read() => TestContext.WriteLine(this.TestContext.TestName + base.TestContext.TestName);
                    }
                    """),
                ("DerivedTests.cs", """
                    using CloudNimble.Breakdance.Extensions.MSTest2;

                    public class DerivedTests : OrdersTests
                    {
                        public string Name() => TestContext.TestName;
                    }
                    """));

            var fixedProject = await FixAllAsync(project);

            (await GetTextAsync(fixedProject, "OrdersTests.cs")).Should().Be("""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;

                public class OrdersTests : BreakdanceTestBase
                {
                    public void Read() => CurrentTestContext.WriteLine(CurrentTestContext.TestName + CurrentTestContext.TestName);
                }
                """);
            (await GetTextAsync(fixedProject, "DerivedTests.cs")).Should().Be("""

                public class DerivedTests : OrdersTests
                {
                    public string Name() => CurrentTestContext.TestName;
                }
                """);

            // The fixed code must compile with the generated CurrentTestContext, as the build adds it.
            var compilation = await fixedProject.GetCompilationAsync();
            var driver = CSharpGeneratorDriver.Create([new BreakdanceTestContextGenerator().AsSourceGenerator()], parseOptions: (CSharpParseOptions)fixedProject.ParseOptions!);
            driver.RunGeneratorsAndUpdateCompilation(compilation!, out var withGeneratedCode, out _);
            var errors = withGeneratedCode.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            errors.Should().BeEmpty();
        }

        [TestMethod]
        public async Task Fix_LeavesAssignmentsNameofOtherInstancesAndNonBaseUsesAlone()
        {
            // The analyzer reports only base classes: a diagnostic on typeof or the field would offer no fix and fail FixAllAsync.
            var project = CreateProject(("Tests.cs", """
                using CloudNimble.Breakdance.Extensions.MSTest2;

                public class Tests : BreakdanceMSTestBase
                {
                    public BreakdanceMSTestBase Field;
                    public System.Type Type => typeof(BreakdanceMSTestBase);
                    public void Assign() => TestContext = null;
                    public string Name() => nameof(TestContext);
                    public object Other(Tests other) => other.TestContext;
                }
                """));

            (await GetTextAsync(await FixAllAsync(project), "Tests.cs")).Should().Contain("public class Tests : BreakdanceTestBase")
                .And.Contain("public BreakdanceMSTestBase Field;").And.Contain("TestContext = null;").And.Contain("nameof(TestContext)")
                .And.Contain("other.TestContext").And.NotContain("CurrentTestContext");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Runs <see cref="BreakdanceMSTestBaseAnalyzer"/> on a project.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <returns>The analyzer's diagnostics.</returns>
        private static async Task<IReadOnlyList<Diagnostic>> AnalyzeAsync(Project project)
        {
            var compilation = await project.GetCompilationAsync();
            return await compilation!.WithAnalyzers([new BreakdanceMSTestBaseAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        }

        /// <summary>
        /// Creates a project that references the shared runtime, MSTest, Breakdance.Assemblies and Breakdance.Extensions.MSTest2, as
        /// one that uses the package does.
        /// </summary>
        /// <param name="files">The file names and sources.</param>
        /// <returns>The project.</returns>
        private static Project CreateProject(params (string Name, string Source)[] files)
        {
            // Only the shared runtime: the test host's trusted assemblies also hold this project's own dependencies.
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            Type[] libraries = [typeof(TestClassAttribute), typeof(TestContext), typeof(BreakdanceTestBase), typeof(BreakdanceMSTestBase)];
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Concat(libraries.Select(type => type.Assembly.Location))
                .Select(path => MetadataReference.CreateFromFile(path));

            var project = new AdhocWorkspace().AddProject(ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Create(),
                "Consumer",
                "Consumer",
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                metadataReferences: references));

            var solution = project.Solution;
            foreach (var (name, source) in files)
            {
                solution = solution.AddDocument(DocumentId.CreateNewId(project.Id), name, SourceText.From(source));
            }

            return solution.GetProject(project.Id)!;
        }

        /// <summary>
        /// Applies the code fix to every BREAK7001, one at a time, the way an IDE does.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <returns>The fixed project.</returns>
        private static async Task<Project> FixAllAsync(Project project)
        {
            while ((await AnalyzeAsync(project)).FirstOrDefault() is { } diagnostic)
            {
                var document = project.GetDocument(diagnostic.Location.SourceTree!)!;
                var actions = new List<CodeAction>();
                var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
                await new BreakdanceMSTestBaseCodeFixProvider().RegisterCodeFixesAsync(context);

                var action = actions.Should().ContainSingle().Which;
                var operations = await action.GetOperationsAsync(CancellationToken.None);
                project = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetProject(project.Id)!;
            }

            return project;
        }

        /// <summary>
        /// Gets the text of one of a project's documents.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <param name="name">The document's name.</param>
        /// <returns>The text.</returns>
        private static async Task<string> GetTextAsync(Project project, string name) =>
            (await project.Documents.Single(document => document.Name == name).GetTextAsync()).ToString();

        #endregion

    }

}
