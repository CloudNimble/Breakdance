using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudNimble.Breakdance.Analyzers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies the Public API report Breakdance writes at compile time, from metadata, on Roslyn 4.8.
    /// </summary>
    [TestClass]
    public class PublicApiReportWriterTests
    {

        #region Fields

        /// <summary>
        /// A library that uses the features Roslyn 4.8 knows, up to C# 12.
        /// </summary>
        private const string CSharp12Source = """
            #nullable enable
            using System;
            using System.Collections.Generic;

            namespace Lib
            {
                public delegate void Changed(object sender, string? name);

                public enum Size : byte { Small = 1, Large = 2 }

                public interface IShape { double Area { get; } }

                public abstract class Shape : IShape, IComparable<Shape>
                {
                    protected Shape() { }
                    public abstract double Area { get; }
                    public int CompareTo(Shape? other) => 0;
                    protected internal virtual void Draw() { }
                    internal void Hidden() { }
                }

                public sealed class Square : Shape
                {
                    public const int Sides = 4;
                    public static readonly string Name = "square";
                    public Square(double side) => Side = side;
                    public double Side { get; init; }
                    public required string Label { get; set; }
                    public override double Area => Side * Side;
                    public event EventHandler? Resized;
                    public string this[int index] => "";
                    public static Square operator +(Square left, double right) => left;
                    public static explicit operator double(Square square) => square.Side;
                }

                public static class Tools
                {
                    public static T Pick<T, TKey>(IEnumerable<T> items, TKey key, int count = 3, string? label = null, Size size = Size.Large, params int[] values) where T : class, new() where TKey : notnull => default!;
                    public static void Refs(ref int a, in int b, out int c, ref readonly int d, scoped Span<int> e) { c = 0; }
                    public static int Twice(this int value) => value * 2;
                    [Obsolete("Use Pick.")]
                    public static void Old() { }
                    public static bool TryRead(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value) { value = key; return true; }
                    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(text))]
                    public static string? Echo(string? text, [System.Runtime.CompilerServices.CallerMemberName] string caller = "") => text;
                }

                [return: System.Diagnostics.CodeAnalysis.MaybeNull]
                public delegate T Produce<T>([System.Diagnostics.CodeAnalysis.DisallowNull] T seed);

                public record Point(int X, int Y);

                public readonly record struct Pair(int Left, int Right);

                public ref struct Cursor { public int Position; }

                public class Outer<T> where T : struct
                {
                    public class Inner { }
                    protected class Nested { }
                    private class Secret { }
                }

                internal class Invisible { }
            }
            """;

        /// <summary>
        /// A library that uses C# 13, 14 and 15 features, which Roslyn 4.8 can only read from the metadata the compiler writes.
        /// </summary>
        private const string CSharp15Source = """
            using System;
            using System.Collections.Generic;

            namespace Lib
            {
                public record Cat(string Name);

                public record Dog(string Name);

                public union Pet(Cat, Dog);

                public closed class Shape { }

                public sealed class Circle : Shape { }

                public class Counter
                {
                    public void operator +=(int value) { }
                    public void operator checked -=(int value) { }
                    public void operator -=(int value) { }
                    public void operator ++() { }
                    public void Spans(params ReadOnlySpan<int> values) { }
                    public void Lists(params List<string> values) { }
                }

                [System.Runtime.CompilerServices.InlineArray(4)]
                public struct Four
                {
                    private int _element;
                }

                public static class Helpers
                {
                    public static int Classic(this string text) => text.Length;

                    // Same name, arity and parameter count as the implementation of Put(T item), with a different parameter type.
                    public static int Put<T>(this List<T> list, int value) where T : class => value;

                    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
                    public static void Preferred(this string text) { }

                    extension<T>(List<T> list) where T : class
                    {
                        public T First => list[0];
                        public T this[Index index] => list[index];
                        [return: System.Diagnostics.CodeAnalysis.NotNull]
                        public static List<T> Empty() => new();
                        public void AddTwice(T item) { list.Add(item); list.Add(item); }
                        public void Put(T item) { }
                        public void Put([System.Diagnostics.CodeAnalysis.StringSyntax("Regex")] string text) { }
                    }

                    extension([System.Diagnostics.CodeAnalysis.NotNull] string? text)
                    {
                        [Obsolete("Use Length.")]
                        public int Twice => text!.Length * 2;
                    }
                }
            }
            """;

        #endregion

        #region Properties

        /// <summary>
        /// The context of the running test, which MSTest sets.
        /// </summary>
        public TestContext TestContext { get; set; } = null!;

        #endregion

        #region Public Methods

        [TestMethod]
        public void Write_CSharp12Features_AsCSharpDeclarations()
        {
            var report = PublicApiReportWriter.Write(CompileInMemory(CSharp12Source), "Lib.dll", BreakdancePublicApiGenerator.AllTypesFilter);

            TestContext.WriteLine(report);
            report.Should().Be(ReadExpectedReport("CSharp12.txt"));
        }

        [TestMethod]
        public void Write_CSharp13To15Features_FromTheMetadataTheCompilerWrites()
        {
            using var testProject = new BreakdanceTestProject();
            var libraryProject = testProject.WriteLibraryProject("Lib", CSharp15Source, "net11.0");
            var (exitCode, output) = testProject.RunDotNet($"build {libraryProject} -c {BreakdanceTestProject.Configuration} -nologo");
            exitCode.Should().Be(0, output);

            var assemblyPath = Path.Combine(testProject.Directory, "Lib", BreakdanceTestProject.OutputPath("net11.0", "Lib.dll"));
            var report = PublicApiReportWriter.Write(LoadFromMetadata(File.ReadAllBytes(assemblyPath), GetNet11ReferencePack()), "Lib.dll", BreakdancePublicApiGenerator.AllTypesFilter);

            TestContext.WriteLine(report);
            report.Should().Be(ReadExpectedReport("CSharp15.txt"));
        }

        [TestMethod]
        [DataRow("Lib.Square", new[] { "public sealed class Lib.Square : Lib.Shape" })]
        [DataRow("Lib.Outer`1+*", new[] { "public class Lib.Outer<T>.Inner", "protected class Lib.Outer<T>.Nested" })]
        [DataRow("Lib.S*,Lib.Size", new[] { "public abstract class Lib.Shape : Lib.IShape, System.IComparable<Lib.Shape>", "public enum Lib.Size : byte", "public sealed class Lib.Square : Lib.Shape" })]
        public void Write_WithAFilter_WritesOnlyTheTypesItSelects_ByTheirMetadataNames(string filter, string[] expectedDeclarations)
        {
            var report = PublicApiReportWriter.Write(CompileInMemory(CSharp12Source), "Lib.dll", filter);

            report.Split('\n').Where(line => line.StartsWith("public ", StringComparison.Ordinal) || line.StartsWith("protected ", StringComparison.Ordinal))
                .Should().Equal(expectedDeclarations);
        }

        [TestMethod]
        public void Write_WhenTheFilterSelectsNoPublicType_ReturnsAnEmptyString()
        {
            PublicApiReportWriter.Write(CompileInMemory(CSharp12Source), "Lib.dll", "Lib.Invisible,Lib.Missing").Should().BeEmpty();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Compiles a library in memory and reads it back as metadata, the way the generator sees a reference.
        /// </summary>
        /// <param name="source">The library's source.</param>
        /// <returns>The library's assembly symbol, read from metadata.</returns>
        private static IAssemblySymbol CompileInMemory(string source)
        {
            var runtime = GetRuntimeReferences();
            var library = CSharpCompilation.Create(
                "Lib",
                [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp12))],
                runtime,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            using var stream = new MemoryStream();
            var result = library.Emit(stream);
            result.Success.Should().BeTrue(string.Join(Environment.NewLine, result.Diagnostics));

            return LoadFromMetadata(stream.ToArray(), runtime);
        }

        /// <summary>
        /// Gets the reference assemblies of .NET 11 from the SDK's targeting pack, which the C# 15 library compiles against.
        /// </summary>
        /// <returns>The references.</returns>
        private static List<MetadataReference> GetNet11ReferencePack()
        {
            // The shared framework is at <dotnet>/shared/Microsoft.NETCore.App/<version>; the packs are next to it.
            var dotnetRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "..", "..", ".."));
            var pack = new DirectoryInfo(Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref")).GetDirectories("11.*")
                .OrderByDescending(directory => Version.TryParse(directory.Name.Split('-')[0], out var version) ? version : new Version())
                .First();

            return [.. Directory.GetFiles(Path.Combine(pack.FullName, "ref", "net11.0"), "*.dll").Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
        }

        /// <summary>
        /// Gets the shared framework the tests run on, as references.
        /// </summary>
        /// <returns>The references.</returns>
        private static List<MetadataReference> GetRuntimeReferences()
        {
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            return [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
        }

        /// <summary>
        /// Reads an assembly's image as a reference of a compilation that has nothing else, as the generator's lookups do.
        /// </summary>
        /// <param name="image">The assembly's bytes.</param>
        /// <param name="frameworkReferences">The framework the assembly was compiled against.</param>
        /// <returns>The assembly symbol.</returns>
        private static IAssemblySymbol LoadFromMetadata(byte[] image, IEnumerable<MetadataReference> frameworkReferences)
        {
            var reference = MetadataReference.CreateFromImage(image);
            var compilation = CSharpCompilation.Create(assemblyName: null, references: frameworkReferences.Append(reference));
            return (IAssemblySymbol)compilation.GetAssemblyOrModuleSymbol(reference)!;
        }

        /// <summary>
        /// Reads an expected report from the <c>ExpectedReports</c> folder, with <c>\n</c> line endings as the writer produces.
        /// </summary>
        /// <param name="fileName">The file name, such as <c>CSharp12.txt</c>.</param>
        /// <returns>The expected report.</returns>
        private static string ReadExpectedReport(string fileName) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ExpectedReports", fileName)).Replace("\r\n", "\n");

        #endregion

    }

}
