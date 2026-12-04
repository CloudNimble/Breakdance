using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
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
            var (fixedSource, diagnostics) = await FixAllAsync(source);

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

            var (fixedSource, diagnostics) = await FixAllAsync(source);

            diagnostics.Count(diagnostic => diagnostic.Id == BreakdanceManifestGeneratorCodeFixProvider.DiagnosticId).Should().Be(2);
            fixedSource.Should().Be(source);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Applies the code fix to every BREAK7000 in a source file, one at a time, the way an IDE does.
        /// </summary>
        /// <param name="source">The source file.</param>
        /// <returns>The fixed source, and the diagnostics of the fixed compilation.</returns>
        private static async Task<(string Source, IReadOnlyList<Diagnostic> Diagnostics)> FixAllAsync(string source)
        {
            using var workspace = new AdhocWorkspace();
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Append(typeof(BreakdanceBaselineAttribute).Assembly.Location)
                .Select(path => MetadataReference.CreateFromFile(path));
            var project = workspace.AddProject(ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Create(),
                "Consumer",
                "Consumer",
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                metadataReferences: references));
            var document = workspace.AddDocument(project.Id, "Generators.cs", SourceText.From(source));
            var provider = new BreakdanceManifestGeneratorCodeFixProvider();
            var skipped = 0;

            while (true)
            {
                var compilation = await document.Project.GetCompilationAsync();
                var diagnostics = compilation.GetDiagnostics();
                var pending = diagnostics.Where(diagnostic => diagnostic.Id == BreakdanceManifestGeneratorCodeFixProvider.DiagnosticId).Skip(skipped).FirstOrDefault();
                if (pending is null)
                {
                    return ((await document.GetTextAsync()).ToString(), diagnostics);
                }

                var actions = new List<CodeAction>();
                await provider.RegisterCodeFixesAsync(new CodeFixContext(document, pending, (action, _) => actions.Add(action), CancellationToken.None));
                if (actions.Count == 0)
                {
                    skipped++;
                    continue;
                }

                actions.Should().ContainSingle().Which.Title.Should().Be(BreakdanceManifestGeneratorCodeFixProvider.Title);
                var operations = await actions[0].GetOperationsAsync(CancellationToken.None);
                document = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id);
            }
        }

        #endregion

    }

}
