using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CloudNimble.Breakdance.Assemblies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// Builds the compilation the generator and analyzer benchmarks run on: a test project of ordinary classes, some with
    /// baseline generators and one with a Public API opt-in, as Breakdance sees it on every edit.
    /// </summary>
    public static class BenchmarkCompilation
    {

        #region Fields

        private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

        #endregion

        #region Public Methods

        /// <summary>
        /// Creates the compilation.
        /// </summary>
        /// <param name="classCount">The number of classes, each in its own file with a few members.</param>
        /// <param name="generatorCount">How many of the classes declare a <c>[BreakdanceBaseline]</c> method.</param>
        /// <param name="publicApiFilter">
        /// The <c>Filter</c> of the <c>[BreakdancePublicApi&lt;BreakdanceTestBase&gt;]</c> opt-in, or <see langword="null"/> for a
        /// project that marks no assembly.
        /// </param>
        /// <returns>The compilation.</returns>
        /// <remarks><c>Class0</c> never has a generator and <c>Class1</c> always does, so <see cref="Edit"/> can edit either kind.</remarks>
        public static CSharpCompilation Create(int classCount, int generatorCount, string publicApiFilter = "Assembly")
        {
            var trees = new List<SyntaxTree>(classCount + 1);
            if (publicApiFilter is not null)
            {
                trees.Add(Parse("PublicApi.cs", $$"""
                    using CloudNimble.Breakdance.Assemblies;

                    namespace Bench
                    {
                        [BreakdancePublicApi<BreakdanceTestBase>(Filter = "{{publicApiFilter}}")]
                        public class PublicApiTests { }
                    }
                    """));
            }

            for (var i = 0; i < classCount; i++)
            {
                trees.Add(Parse($"Class{i}.cs", GetClassSource(i, IsGenerator(i, generatorCount), edit: 0)));
            }

            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Append(typeof(BreakdanceBaselineAttribute).Assembly.Location)
                .Select(path => MetadataReference.CreateFromFile(path));

            return CSharpCompilation.Create("Bench.Tests", trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        }

        /// <summary>
        /// Returns the compilation with the body of an ordinary method changed, as after one keystroke. Nothing Breakdance
        /// generates depends on that body.
        /// </summary>
        /// <param name="compilation">The compilation to edit.</param>
        /// <param name="edit">A number that makes the new body differ from earlier ones.</param>
        /// <param name="isGenerator">Whether to edit a class that declares a baseline generator (<c>Class1</c>) or one that does not (<c>Class0</c>).</param>
        /// <returns>The edited compilation.</returns>
        public static CSharpCompilation Edit(CSharpCompilation compilation, int edit, bool isGenerator)
        {
            var index = isGenerator ? 1 : 0;
            var fileName = $"Class{index}.cs";
            var oldTree = compilation.SyntaxTrees.Single(tree => tree.FilePath == fileName);
            return compilation.ReplaceSyntaxTree(oldTree, Parse(fileName, GetClassSource(index, isGenerator, edit)));
        }

        /// <summary>
        /// Gets the build properties the Breakdance build integration passes to the compiler.
        /// </summary>
        /// <param name="isTestingPlatform">Whether the project runs on Microsoft.Testing.Platform; otherwise it is a VSTest project whose entry point Breakdance took over.</param>
        /// <returns>The <c>build_property.*</c> values.</returns>
        public static Dictionary<string, string> GetBuildProperties(bool isTestingPlatform) => new()
        {
            ["build_property.TargetFramework"] = "net10.0",
            ["build_property.BreakdanceTargetFrameworks"] = "net10.0",
            ["build_property.BreakdanceDefaultTargetFramework"] = "net10.0",
            ["build_property.MSBuildProjectDirectory"] = Path.Combine(Path.GetTempPath(), "Bench.Tests"),
            ["build_property.IsTestingPlatformApplication"] = isTestingPlatform ? "true" : "false",
            ["build_property.BreakdanceEnabled"] = isTestingPlatform ? "false" : "true",
            ["build_property.BreakdanceOriginalStartupObject"] = string.Empty,
        };

        #endregion

        #region Private Methods

        /// <summary>
        /// Writes one class: a few properties and methods, and a baseline generator when asked.
        /// </summary>
        /// <param name="index">The class number.</param>
        /// <param name="isGenerator">Whether the class declares a <c>[BreakdanceBaseline]</c> method.</param>
        /// <param name="edit">A number written into a method body, so an edit changes the file.</param>
        /// <returns>The C# source.</returns>
        private static string GetClassSource(int index, bool isGenerator, int edit)
        {
            var sb = new StringBuilder();
            sb.AppendLine("using System.IO;");
            sb.AppendLine("using System.Threading.Tasks;");
            sb.AppendLine("using CloudNimble.Breakdance.Assemblies;");
            sb.AppendLine();
            sb.AppendLine("namespace Bench");
            sb.AppendLine("{");
            sb.AppendLine($"    public class Class{index}");
            sb.AppendLine("    {");
            sb.AppendLine("        public string Name { get; set; }");
            sb.AppendLine("        public int Count { get; set; }");
            sb.AppendLine($"        public int Compute(int value) => value * {edit + 2} + Count;");
            sb.AppendLine("        public override string ToString() => $\"{Name} {Count}\";");

            if (isGenerator)
            {
                sb.AppendLine(index % 2 == 0 ? "        [BreakdanceBaseline(PerTfm = true)]" : "        [BreakdanceBaseline]");
                sb.AppendLine($"        public static Task WriteBaseline{index}(string projectPath, string tfm) => File.WriteAllTextAsync(Path.Combine(projectPath, tfm), \"{index}\");");
            }

            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        /// <summary>
        /// Whether a class declares a baseline generator: <c>Class1</c> through <c>Class{generatorCount}</c> do.
        /// </summary>
        /// <param name="index">The class number.</param>
        /// <param name="generatorCount">How many classes declare one.</param>
        /// <returns><see langword="true"/> when the class declares a generator.</returns>
        private static bool IsGenerator(int index, int generatorCount) => index >= 1 && index <= generatorCount;

        /// <summary>
        /// Parses a file with the benchmark's parse options.
        /// </summary>
        /// <param name="path">The file path.</param>
        /// <param name="source">The C# source.</param>
        /// <returns>The syntax tree.</returns>
        private static SyntaxTree Parse(string path, string source) => CSharpSyntaxTree.ParseText(source, ParseOptions, path);

        #endregion

    }

}
