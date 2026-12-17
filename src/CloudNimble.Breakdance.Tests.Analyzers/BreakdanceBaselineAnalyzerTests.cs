using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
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
    /// Verifies BREAK1102 and the code fix that adds <c>partial</c> to a type that holds a baseline method.
    /// </summary>
    [TestClass]
    public class BreakdanceBaselineAnalyzerTests
    {

        #region Public Methods

        [TestMethod]
        public async Task Analyze_NonPartialClassWithABaselineMethod_ReportsBreak1102OnTheTypeName()
        {
            var document = CreateDocument("""
                using CloudNimble.Breakdance.Assemblies;

                public class Generators
                {
                    [BreakdanceBaseline]
                    public void Write(string projectPath) { }
                }
                """);

            var diagnostic = (await AnalyzeAsync(document.Project)).Should().ContainSingle(d => d.Id == "BREAK1102").Which;

            diagnostic.Severity.Should().Be(DiagnosticSeverity.Info);
            diagnostic.GetMessage().Should().Be("The class 'Generators' has a [BreakdanceBaseline] method and is not partial. Make 'Generators' partial.");
            var source = (await document.GetTextAsync()).ToString();
            diagnostic.Location.SourceSpan.Should().Be(new TextSpan(source.IndexOf("Generators", StringComparison.Ordinal), "Generators".Length));
        }

        [TestMethod]
        public async Task Analyze_PartialClassWithABaselineMethod_ReportsNothing()
        {
            var document = CreateDocument("""
                using CloudNimble.Breakdance.Assemblies;

                public partial class Generators
                {
                    [BreakdanceBaseline]
                    public void Write(string projectPath) { }
                }
                """);

            (await AnalyzeAsync(document.Project)).Where(diagnostic => diagnostic.Id == "BREAK1102").Should().BeEmpty();
        }

        [TestMethod]
        public async Task Analyze_StaticClassWithABaselineMethod_ReportsNothing()
        {
            var document = CreateDocument("""
                using CloudNimble.Breakdance.Assemblies;

                public static class Generators
                {
                    [BreakdanceBaseline]
                    public static void Write(string projectPath) { }
                }
                """);

            (await AnalyzeAsync(document.Project)).Where(diagnostic => diagnostic.Id == "BREAK1102").Should().BeEmpty();
        }

        [TestMethod]
        public async Task Analyze_TwoBaselineMethodsOnTheSameClass_ReportsOnce()
        {
            var document = CreateDocument("""
                using CloudNimble.Breakdance.Assemblies;

                public class Generators
                {
                    [BreakdanceBaseline]
                    public void First(string projectPath) { }

                    [BreakdanceBaseline]
                    public void Second(string projectPath) { }
                }
                """);

            (await AnalyzeAsync(document.Project)).Where(diagnostic => diagnostic.Id == "BREAK1102").Should().ContainSingle();
        }

        [TestMethod]
        public async Task Analyze_NestedNonPartialTypes_ReportsEachTypeThatIsNotPartial()
        {
            var document = CreateDocument("""
                using CloudNimble.Breakdance.Assemblies;

                public class Outer
                {
                    public class Inner
                    {
                        [BreakdanceBaseline]
                        public void Write(string projectPath) { }
                    }
                }
                """);

            var diagnostics = (await AnalyzeAsync(document.Project)).Where(diagnostic => diagnostic.Id == "BREAK1102").ToList();

            diagnostics.Select(diagnostic => diagnostic.GetMessage()).Should().BeEquivalentTo(
                "The class 'Outer' has a [BreakdanceBaseline] method and is not partial. Make 'Outer' partial.",
                "The class 'Inner' has a [BreakdanceBaseline] method and is not partial. Make 'Inner' partial.");
        }

        [TestMethod]
        public async Task Analyze_PartialInnerInNonPartialOuter_ReportsOnlyTheOuter()
        {
            var document = CreateDocument("""
                using CloudNimble.Breakdance.Assemblies;

                public class Outer
                {
                    public partial class Inner
                    {
                        [BreakdanceBaseline]
                        public void Write(string projectPath) { }
                    }
                }
                """);

            var diagnostic = (await AnalyzeAsync(document.Project)).Should().ContainSingle(d => d.Id == "BREAK1102").Which;
            diagnostic.GetMessage().Should().Be("The class 'Outer' has a [BreakdanceBaseline] method and is not partial. Make 'Outer' partial.");
        }

        [TestMethod]
        public async Task Analyze_FileLocalClass_ReportsNothing()
        {
            var document = CreateDocument("""
                using CloudNimble.Breakdance.Assemblies;

                file class Generators
                {
                    [BreakdanceBaseline]
                    public void Write(string projectPath) { }
                }
                """);

            (await AnalyzeAsync(document.Project)).Where(diagnostic => diagnostic.Id == "BREAK1102").Should().BeEmpty();
        }

        [TestMethod]
        public async Task CodeFix_AddsPartialToTheClass()
        {
            var document = CreateDocument("""
                using CloudNimble.Breakdance.Assemblies;

                public class Generators
                {
                    [BreakdanceBaseline]
                    public void Write(string projectPath) { }
                }
                """);
            var diagnostic = (await AnalyzeAsync(document.Project)).Should().ContainSingle(d => d.Id == "BREAK1102").Which;

            var action = (await GetFixesAsync(document, diagnostic)).Should().ContainSingle().Which;
            action.Title.Should().Be(BreakdancePartialClassCodeFixProvider.Title);
            var operations = await action.GetOperationsAsync(CancellationToken.None);
            var fixedDocument = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;

            (await fixedDocument.GetTextAsync()).ToString().Should().Contain("public partial class Generators");
            (await AnalyzeAsync(fixedDocument.Project)).Where(d => d.Id == "BREAK1102").Should().BeEmpty();
        }

        [TestMethod]
        [DataRow(FixAllScope.Document, true, false, false)]
        [DataRow(FixAllScope.Project, true, true, false)]
        [DataRow(FixAllScope.Solution, true, true, true)]
        public async Task GetFixAllProvider_FixesEveryNonPartialClassInTheScope(FixAllScope scope, bool first, bool second, bool other)
        {
            const string source = """
                using CloudNimble.Breakdance.Assemblies;

                public class {0}
                {
                    [BreakdanceBaseline]
                    public void Write(string projectPath) { }
                }

                public class {0}Other
                {
                    [BreakdanceBaseline]
                    public void Write(string projectPath) { }
                }
                """;
            using var workspace = new AdhocWorkspace();
            var firstDocument = workspace.AddDocument(AddProject(workspace, "Consumer").Id, "First.cs", SourceText.From(source.Replace("{0}", "First")));
            var secondDocument = workspace.AddDocument(firstDocument.Project.Id, "Second.cs", SourceText.From(source.Replace("{0}", "Second")));
            var otherDocument = workspace.AddDocument(AddProject(workspace, "Other").Id, "Other.cs", SourceText.From(source.Replace("{0}", "Other")));

            var solution = await FixAllAsync(workspace.CurrentSolution.GetDocument(firstDocument.Id)!, scope);

            (await solution.GetDocument(firstDocument.Id)!.GetTextAsync()).ToString().Should().Be(Expected(first, "First"));
            (await solution.GetDocument(secondDocument.Id)!.GetTextAsync()).ToString().Should().Be(Expected(second, "Second"));
            (await solution.GetDocument(otherDocument.Id)!.GetTextAsync()).ToString().Should().Be(Expected(other, "Other"));

            string Expected(bool shouldFix, string name) => (shouldFix
                ? source.Replace("public class", "public partial class")
                : source).Replace("{0}", name);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Adds a C# project that references Breakdance.Assemblies to a workspace.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <param name="name">The project's name.</param>
        /// <returns>The project.</returns>
        private static Project AddProject(AdhocWorkspace workspace, string name)
        {
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Append(typeof(BreakdanceBaselineAttribute).Assembly.Location)
                .Select(path => MetadataReference.CreateFromFile(path));

            return workspace.AddProject(ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Create(),
                name,
                name,
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                metadataReferences: references));
        }

        /// <summary>
        /// Runs <see cref="BreakdanceBaselineAnalyzer"/> on a project.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <returns>The analyzer's diagnostics.</returns>
        private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(Project project)
        {
            var compilation = await project.GetCompilationAsync();
            return await compilation!.WithAnalyzers([new BreakdanceBaselineAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        }

        /// <summary>
        /// Creates a one-document project that references Breakdance.Assemblies.
        /// </summary>
        /// <param name="source">The source file.</param>
        /// <returns>The document.</returns>
        private static Document CreateDocument(string source)
        {
            var workspace = new AdhocWorkspace();
            return workspace.AddDocument(AddProject(workspace, "Consumer").Id, "Generators.cs", SourceText.From(source));
        }

        /// <summary>
        /// Creates the BREAK1102 code fix provider.
        /// </summary>
        /// <returns>The provider.</returns>
        private static CodeFixProvider CreateCodeFixProvider() => new BreakdancePartialClassCodeFixProvider();

        /// <summary>
        /// Runs the code fix's Fix All over a scope, with the analyzer's diagnostics, the way Visual Studio does.
        /// </summary>
        /// <param name="document">The document Fix All is started from.</param>
        /// <param name="scope">The scope to fix.</param>
        /// <returns>The fixed solution.</returns>
        private static async Task<Solution> FixAllAsync(Document document, FixAllScope scope)
        {
            var provider = CreateCodeFixProvider();
            provider.GetFixAllProvider().Should().NotBeNull();
            provider.GetFixAllProvider().GetSupportedFixAllScopes().Should().Contain(scope);
            var context = new FixAllContext(
                document,
                provider,
                scope,
                BreakdancePartialClassCodeFixProvider.Title,
                provider.FixableDiagnosticIds,
                new AnalyzerFixAllDiagnosticProvider(),
                CancellationToken.None);

            var action = await provider.GetFixAllProvider().GetFixAsync(context);
            action.Should().NotBeNull("Fix All has to return an action when the host supplies BREAK1102");
            var operations = await action!.GetOperationsAsync(CancellationToken.None);

            return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        }

        /// <summary>
        /// Asks the code fix for its actions on a diagnostic.
        /// </summary>
        /// <param name="document">The document the diagnostic is in.</param>
        /// <param name="diagnostic">The diagnostic.</param>
        /// <returns>The registered actions.</returns>
        private static async Task<List<CodeAction>> GetFixesAsync(Document document, Diagnostic diagnostic)
        {
            var actions = new List<CodeAction>();
            await CreateCodeFixProvider().RegisterCodeFixesAsync(
                new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None));
            return actions;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Returns BREAK1102 diagnostics from <see cref="BreakdanceBaselineAnalyzer"/>, the way Visual Studio supplies
        /// analyzer diagnostics to Fix All.
        /// </summary>
        private sealed class AnalyzerFixAllDiagnosticProvider : FixAllContext.DiagnosticProvider
        {

            public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
                (await AnalyzeAsync(project)).Where(diagnostic => diagnostic.Id == BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial.Id);

            public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
            {
                var tree = await document.GetSyntaxTreeAsync(cancellationToken);
                return (await AnalyzeAsync(document.Project)).Where(diagnostic => diagnostic.Id == BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial.Id && diagnostic.Location.SourceTree == tree);
            }

            public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
                Task.FromResult<IEnumerable<Diagnostic>>([]);

        }

        #endregion

    }

}
