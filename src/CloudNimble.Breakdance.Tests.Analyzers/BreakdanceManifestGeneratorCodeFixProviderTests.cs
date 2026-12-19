using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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

    [TestClass]
    public class BreakdanceManifestGeneratorCodeFixProviderTests
    {

        #region Public Methods

        [TestMethod]
        [DataRow(
            "using CloudNimble.Breakdance.Assemblies; public static class G { [BreakdanceManifestGenerator] public static void M() { } }",
            "using CloudNimble.Breakdance.Assemblies; public static class G { [BreakdanceBaseline] public static void M() { } }")]
        [DataRow(
            "using CloudNimble.Breakdance.Assemblies; public static class G { [BreakdanceManifestGeneratorAttribute()] public static void M() { } }",
            "using CloudNimble.Breakdance.Assemblies; public static class G { [BreakdanceBaseline()] public static void M() { } }")]
        [DataRow(
            "public static class G { [CloudNimble.Breakdance.Assemblies.BreakdanceManifestGenerator] public static void M() { } }",
            "public static class G { [CloudNimble.Breakdance.Assemblies.BreakdanceBaseline] public static void M() { } }")]
        [DataRow(
            "using Legacy = CloudNimble.Breakdance.Assemblies.BreakdanceManifestGeneratorAttribute; public static class G { [Legacy] public static void M() { } }",
            "using Legacy = CloudNimble.Breakdance.Assemblies.BreakdanceManifestGeneratorAttribute; public static class G { [CloudNimble.Breakdance.Assemblies.BreakdanceBaseline] public static void M() { } }")]
        [DataRow(
            "using System; using CloudNimble.Breakdance.Assemblies; public static class G { [CLSCompliant(true), BreakdanceManifestGenerator] public static void A() { } [BreakdanceManifestGenerator] public static void B() { } }",
            "using System; using CloudNimble.Breakdance.Assemblies; public static class G { [CLSCompliant(true), BreakdanceBaseline] public static void A() { } [BreakdanceBaseline] public static void B() { } }")]
        public async Task RegisterCodeFixes_ReplacesTheAttributeWithBreakdanceBaseline(string source, string expected)
        {
            var (fixedSource, diagnostics) = await ApplyFixesOneAtATime(source);

            fixedSource.Should().Be(expected);
            diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error || diagnostic.Id == BreakdanceManifestGeneratorCodeFixProvider.DiagnosticId)
                .Should().BeEmpty();
        }

        [TestMethod]
        public async Task RegisterCodeFixes_ForAUseThatIsNotTheAttribute_OffersNoFix()
        {
            const string source = """
                using System;
                using CloudNimble.Breakdance.Assemblies;

                [AttributeUsage(AttributeTargets.Class)]
                public sealed class TypeNameAttribute(Type type) : Attribute { public Type Type { get; } = type; }

                [TypeName(typeof(BreakdanceManifestGeneratorAttribute))]
                public static class G { public static Type T => typeof(BreakdanceManifestGeneratorAttribute); }
                """;

            var (fixedSource, diagnostics) = await ApplyFixesOneAtATime(source);

            diagnostics.Count(diagnostic => diagnostic.Id == BreakdanceManifestGeneratorCodeFixProvider.DiagnosticId).Should().Be(2);
            fixedSource.Should().Be(source);
        }

        [TestMethod]
        [DataRow(FixAllScope.Document, true, false, false)]
        [DataRow(FixAllScope.Project, true, true, false)]
        [DataRow(FixAllScope.Solution, true, true, true)]
        public async Task GetFixAllProvider_WhenTheHostHasNoDiagnostics_FixesEveryUseInTheScope(FixAllScope scope, bool first, bool second, bool other)
        {
            const string source = "using CloudNimble.Breakdance.Assemblies; public static class {0} { [BreakdanceManifestGenerator] public static void M() { } }";
            const string fixedSource = "using CloudNimble.Breakdance.Assemblies; public static class {0} { [BreakdanceBaseline] public static void M() { } }";
            using var workspace = new AdhocWorkspace();
            var firstDocument = workspace.AddDocument(AddProject(workspace, "Consumer").Id, "First.cs", SourceText.From(source.Replace("{0}", "First")));
            var secondDocument = workspace.AddDocument(firstDocument.Project.Id, "Second.cs", SourceText.From(source.Replace("{0}", "Second")));
            var otherDocument = workspace.AddDocument(AddProject(workspace, "Other").Id, "Other.cs", SourceText.From(source.Replace("{0}", "Other")));

            var solution = await FixAllTestHarness.FixAll(
                workspace.CurrentSolution.GetDocument(firstDocument.Id)!,
                new BreakdanceManifestGeneratorCodeFixProvider(),
                scope);

            (await solution.GetDocument(firstDocument.Id).GetTextAsync()).ToString().Should().Be((first ? fixedSource : source).Replace("{0}", "First"));
            (await solution.GetDocument(secondDocument.Id).GetTextAsync()).ToString().Should().Be((second ? fixedSource : source).Replace("{0}", "Second"));
            (await solution.GetDocument(otherDocument.Id).GetTextAsync()).ToString().Should().Be((other ? fixedSource : source).Replace("{0}", "Other"));
        }

        [TestMethod]
        public async Task GetFixAllProvider_LeavesUsesThatAreNotTheAttributeAndOtherAttributesOfTheSameName()
        {
            const string source = """
                using System;

                namespace Elsewhere
                {
                    public sealed class BreakdanceManifestGeneratorAttribute : Attribute { }

                    public static class G
                    {
                        public static Type T => typeof(CloudNimble.Breakdance.Assemblies.BreakdanceManifestGeneratorAttribute);

                        [BreakdanceManifestGenerator]
                        public static void M() { }

                        [CloudNimble.Breakdance.Assemblies.BreakdanceManifestGenerator]
                        public static void N() { }
                    }
                }
                """;
            using var workspace = new AdhocWorkspace();
            var document = workspace.AddDocument(AddProject(workspace, "Consumer").Id, "Generators.cs", SourceText.From(source));

            var solution = await FixAllTestHarness.FixAll(
                workspace.CurrentSolution.GetDocument(document.Id)!,
                new BreakdanceManifestGeneratorCodeFixProvider(),
                FixAllScope.Solution);

            (await solution.GetDocument(document.Id).GetTextAsync()).ToString().Should().Be(
                source.Replace("[CloudNimble.Breakdance.Assemblies.BreakdanceManifestGenerator]", "[CloudNimble.Breakdance.Assemblies.BreakdanceBaseline]"));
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
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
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
        /// Applies the code fix to every BREAK7000 in a source file, one at a time.
        /// </summary>
        /// <param name="source">The source file.</param>
        /// <returns>The fixed source, and the diagnostics of the fixed compilation.</returns>
        private static async Task<(string Source, IReadOnlyList<Diagnostic> Diagnostics)> ApplyFixesOneAtATime(string source)
        {
            using var workspace = new AdhocWorkspace();
            var project = AddProject(workspace, "Consumer");
            var document = workspace.AddDocument(project.Id, "Generators.cs", SourceText.From(source));
            var solution = await FixAllTestHarness.ApplyFixesOneAtATime(document, new BreakdanceManifestGeneratorCodeFixProvider(), FixAllScope.Document);
            document = solution.GetDocument(document.Id)!;
            var compilation = await document.Project.GetCompilationAsync();
            return ((await document.GetTextAsync()).ToString(), compilation!.GetDiagnostics());
        }

        #endregion

    }

}
