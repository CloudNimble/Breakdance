using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// The DotNetDocs shape: an intermediate base redeclares <c>TestContext</c>, and test classes in other projects read it.
    /// </summary>
    [TestClass]
    public class BreakdanceTestContextCodeFixTests
    {

        #region Public Methods

        /// <summary>
        /// Fix All in the solution removes the property and rewrites every read, and the projects compile.
        /// </summary>
        [TestMethod]
        public async Task FixAll_Solution_RewritesTheIntermediateBaseAndTheReaders()
        {
            using var workspace = new AdhocWorkspace();
            var references = Metadata();
            var shared = Add(workspace, "Shared", references);
            var core = Add(workspace, "Core", references, shared);
            var mintlify = Add(workspace, "Mintlify", references, shared);
            var trigger = AddDocument(workspace, shared, "DotNetDocsTestBase.cs", """
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                using CloudNimble.Breakdance.Assemblies;

                public class DotNetDocsTestBase : BreakdanceTestBase
                {
                    public new required TestContext TestContext { get; set; }
                }
                """);
            AddDocument(workspace, core, "CoreTests.cs", """
                public class CoreTests : DotNetDocsTestBase
                {
                    public void Read()
                    {
                        _ = TestContext.CancellationToken;
                        TestContext.WriteLine("core");
                    }
                }
                """);
            AddDocument(workspace, mintlify, "MintlifyTests.cs", """
                public class MintlifyTests : DotNetDocsTestBase
                {
                    public void Read() => TestContext.WriteLine(this.TestContext.FullyQualifiedTestClassName);
                }
                """);
            trigger = workspace.CurrentSolution.GetDocument(trigger.Id)!;

            var solution = await FixAllTestHarness.FixAll(
                trigger,
                new BreakdanceTestContextPropertyCodeFixProvider(),
                FixAllScope.Solution,
                new BreakdanceTestContextAnalyzer()).ConfigureAwait(false);

            (await TextAsync(solution, "DotNetDocsTestBase.cs")).Should().NotContain("TestContext TestContext");
            (await TextAsync(solution, "CoreTests.cs")).Should().Contain("CurrentTestContext.CancellationToken")
                .And.Contain("CurrentTestContext.WriteLine(\"core\")")
                .And.NotContain(" TestContext.");
            (await TextAsync(solution, "MintlifyTests.cs")).Should().Contain("CurrentTestContext.WriteLine(CurrentTestContext.FullyQualifiedTestClassName)")
                .And.NotContain("this.TestContext");

            foreach (var project in solution.Projects)
            {
                var compilation = await project.GetCompilationAsync().ConfigureAwait(false);
                var driver = CSharpGeneratorDriver.Create(
                    [new BreakdanceTestContextGenerator().AsSourceGenerator()],
                    parseOptions: (CSharpParseOptions)project.ParseOptions!);
                driver.RunGeneratorsAndUpdateCompilation(compilation!, out var compiled, out _);
                compiled.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                    .Select(diagnostic => diagnostic.ToString())
                    .Should().BeEmpty();
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Adds a project, optionally referencing another.
        /// </summary>
        private static ProjectId Add(AdhocWorkspace workspace, string name, System.Collections.Generic.IEnumerable<MetadataReference> references, ProjectId referenced = null)
        {
            var info = ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Create(),
                name,
                name,
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                metadataReferences: references,
                projectReferences: referenced is { } id ? [new ProjectReference(id)] : []);
            return workspace.AddProject(info).Id;
        }

        /// <summary>
        /// Adds a document and returns it from the current solution.
        /// </summary>
        private static Document AddDocument(AdhocWorkspace workspace, ProjectId projectId, string name, string source)
        {
            var id = DocumentId.CreateNewId(projectId);
            workspace.AddDocument(DocumentInfo.Create(
                id,
                name,
                loader: TextLoader.From(TextAndVersion.Create(SourceText.From(source), VersionStamp.Create(), name)),
                filePath: name));
            return workspace.CurrentSolution.GetDocument(id)!;
        }

        /// <summary>
        /// The runtime, MSTest, and Breakdance.Assemblies.
        /// </summary>
        private static MetadataReference[] Metadata()
        {
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Append(typeof(TestClassAttribute).Assembly.Location)
                .Append(typeof(TestContext).Assembly.Location)
                .Append(typeof(BreakdanceTestBase).Assembly.Location)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path))
                .ToArray();
        }

        /// <summary>
        /// The text of the document with <paramref name="name"/>.
        /// </summary>
        private static async Task<string> TextAsync(Solution solution, string name)
        {
            var document = solution.Projects.SelectMany(project => project.Documents).Single(item => item.Name == name);
            return (await document.GetTextAsync().ConfigureAwait(false)).ToString();
        }

        #endregion

    }

}
