using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Assemblies;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies that <see cref="BreakdanceBaselineGenerator"/> emits wrapper tests with framework skip attributes.
    /// </summary>
    [TestClass]
    public class BreakdanceBaselineWrapperTests
    {

        #region Fields

        private const string BaselineSource = """
            using CloudNimble.Breakdance.Assemblies;

            namespace Consumer
            {
                public partial class Generators
                {
                    [BreakdanceBaseline]
                    public void Shared(string projectPath, string tfm) { }
                }
            }
            """;

        #endregion

        #region Public Methods

        [TestMethod]
        public void Generate_DoesNotBakeTheProjectDirectoryIntoGeneratedSource()
        {
            var source = Generate(BaselineSource, "MSTest");

            source.Should().Contain("global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.ProjectPath")
                .And.NotContain("const string ProjectPath")
                .And.NotContain("/tmp");
        }

        [TestMethod]
        public void Generate_WithMSTest_EmitsAWrapperOnThePartialTypeWithConditionAndCategory()
        {
            var source = Generate(BaselineSource, "MSTest");

            source.Should().Contain("public partial class Generators")
                .And.Contain("__BreakdanceGenerate_Shared")
                .And.Contain("TestCategory(global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.Category)")
                .And.Contain("BreakdanceGenerateCondition")
                .And.Contain("ConditionBaseAttribute")
                .And.Contain("BreakdanceGenerate.Run(");
        }

        [TestMethod]
        public void Generate_WithNUnit_EmitsAWrapperWithCategoryAndCondition()
        {
            var source = Generate(BaselineSource, "NUnit");

            source.Should().Contain("__BreakdanceGenerate_Shared")
                .And.Contain("[global::NUnit.Framework.Category(global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.Category)]")
                .And.Contain("IApplyToTest")
                .And.Contain("RunState.Ignored");
        }

        [TestMethod]
        public void Generate_WithXUnitV3_EmitsSkipUnlessOnFact()
        {
            var source = Generate(BaselineSource, "xUnit v3");

            source.Should().Contain("__BreakdanceGenerate_Shared")
                .And.Contain("SkipUnless = \"IsRequested\"")
                .And.Contain("SkipType = typeof(global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate)")
                .And.Contain("[global::Xunit.Trait(\"Category\", global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.Category)]");
        }

        [TestMethod]
        public void Generate_WithXUnitV2_EmitsTraitOnly()
        {
            var source = Generate(BaselineSource, "xUnit v2");

            source.Should().Contain("__BreakdanceGenerate_Shared")
                .And.Contain("[global::Xunit.Fact]")
                .And.NotContain("SkipUnless")
                .And.Contain("[global::Xunit.Trait(\"Category\", global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.Category)]");
        }

        [TestMethod]
        public void Generate_WithTUnit_EmitsSkipAttribute()
        {
            var source = Generate(BaselineSource, "TUnit");

            source.Should().Contain("__BreakdanceGenerate_Shared")
                .And.Contain("BreakdanceGenerateSkip")
                .And.Contain("TUnit.Core.SkipAttribute")
                .And.Contain("[global::TUnit.Core.Category(global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.Category)]");
        }

        [TestMethod]
        public void Generate_WithMSTest_EmitsBreakdanceBaselineTestAttributeThatInjectsTfmFromBreakdanceBaselines()
        {
            var source = Generate(BaselineSource, "MSTest");

            source.Should().Contain("class BreakdanceBaselineTestAttribute")
                .And.Contain("TestMethodAttribute")
                .And.Contain("ITestDataSource")
                .And.Contain("TestDataSourceUnfoldingStrategy.Fold")
                .And.Contain("new object[] { global::CloudNimble.Breakdance.Assemblies.BreakdanceBaselines.TargetFramework }")
                .And.NotContain("new object[] { global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.TargetFramework }");
        }

        [TestMethod]
        public void Generate_WithNUnit_EmitsBreakdanceBaselineTestAttributeThatInjectsTfm()
        {
            var source = Generate(BaselineSource, "NUnit");

            source.Should().Contain("class BreakdanceBaselineTestAttribute")
                .And.Contain("NUnit.Framework.NUnitAttribute")
                .And.Contain("ITestBuilder")
                .And.Contain("new object[] { global::CloudNimble.Breakdance.Assemblies.BreakdanceBaselines.TargetFramework }")
                .And.NotContain("new object[] { global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.TargetFramework }");
        }

        [TestMethod]
        public void Generate_WithXUnitV3_EmitsBreakdanceBaselineTestAttributeAsATheory()
        {
            var source = Generate(BaselineSource, "xUnit v3");

            source.Should().Contain("class BreakdanceBaselineTestAttribute")
                .And.Contain("Xunit.TheoryAttribute")
                .And.Contain("new object[] { global::CloudNimble.Breakdance.Assemblies.BreakdanceBaselines.TargetFramework }")
                .And.NotContain("new object[] { global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.TargetFramework }");
        }

        [TestMethod]
        public void Generate_WithTUnit_EmitsBreakdanceBaselineTestAttribute()
        {
            var source = Generate(BaselineSource, "TUnit");

            source.Should().Contain("class BreakdanceBaselineTestAttribute")
                .And.Contain("TUnit.Core.IDataSourceAttribute")
                .And.Contain("new object[] { global::CloudNimble.Breakdance.Assemblies.BreakdanceBaselines.TargetFramework }")
                .And.NotContain("new object[] { global::CloudNimble.Breakdance.Assemblies.BreakdanceGenerate.TargetFramework }");
        }

        [TestMethod]
        public void Generate_WhenTheTypeIsNotPartial_EmitsAPeerThatConstructsIt()
        {
            var source = Generate("""
                using CloudNimble.Breakdance.Assemblies;

                namespace Consumer
                {
                    public class Generators
                    {
                        [BreakdanceBaseline]
                        public void Shared(string projectPath, string tfm) { }
                    }
                }
                """, "MSTest");

            source.Should().Contain("class Generators_BreakdanceGenerate")
                .And.Contain("new global::Consumer.Generators().Shared(")
                .And.Contain("__BreakdanceGenerate_Shared")
                .And.NotContain("Generators_BreakdanceGenerate :")
                .And.NotContain("partial class Generators");
        }

        [TestMethod]
        public void Generate_WhenTheTypeIsStatic_EmitsANonStaticPeer()
        {
            var source = Generate("""
                using CloudNimble.Breakdance.Assemblies;

                namespace Consumer
                {
                    public static partial class Generators
                    {
                        [BreakdanceBaseline]
                        public static void Shared(string projectPath, string tfm) { }
                    }
                }
                """, "MSTest");

            source.Should().Contain("class Generators_BreakdanceGenerate")
                .And.Contain("global::Consumer.Generators.Shared(")
                .And.NotContain("static class Generators_BreakdanceGenerate")
                .And.NotContain("partial class Generators");
        }

        [TestMethod]
        public void Generate_WhenTheTypeIsSealed_EmitsAPeerThatConstructsIt()
        {
            var source = Generate("""
                using CloudNimble.Breakdance.Assemblies;

                namespace Consumer
                {
                    public sealed class Generators
                    {
                        [BreakdanceBaseline]
                        public void Shared(string projectPath, string tfm) { }
                    }
                }
                """, "MSTest");

            source.Should().Contain("class Generators_BreakdanceGenerate")
                .And.Contain("new global::Consumer.Generators().Shared(")
                .And.NotContain("Generators_BreakdanceGenerate :");
        }

        [TestMethod]
        public void Generate_WithoutATestFramework_DoesNotEmitWrappers()
        {
            var source = Generate(BaselineSource, "none");

            source.Should().NotContain("__BreakdanceGenerate_")
                .And.Contain("GenerateBaselinesAsync");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Runs the baseline generator on <paramref name="source"/> with the named test-framework references.
        /// </summary>
        /// <param name="source">The consumer source.</param>
        /// <param name="framework">Which test framework to reference.</param>
        /// <returns>Every generated file concatenated.</returns>
        private static string Generate(string source, string framework)
        {
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            var metadata = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
                .ToList();
            metadata.Add(MetadataReference.CreateFromFile(typeof(BreakdanceBaselineAttribute).Assembly.Location));

            if (framework == "MSTest")
            {
                metadata.Add(MetadataReference.CreateFromFile(typeof(TestClassAttribute).Assembly.Location));
                metadata.Add(MetadataReference.CreateFromFile(typeof(TestContext).Assembly.Location));
            }

            if (framework == "NUnit")
            {
                metadata.Add(Stub("""
                    namespace NUnit.Framework
                    {
                        public class TestAttribute : System.Attribute { }
                        public class TestFixtureAttribute : System.Attribute { }
                        public class CategoryAttribute : System.Attribute { public CategoryAttribute(string name) { } }
                        public class NUnitAttribute : System.Attribute { }
                    }
                    namespace NUnit.Framework.Interfaces
                    {
                        public enum RunState { Runnable, Ignored, NotRunnable }
                        public interface IApplyToTest { void ApplyToTest(Internal.Test test); }
                    }
                    namespace NUnit.Framework.Internal
                    {
                        public class Test { public Interfaces.RunState RunState { get; set; } public PropertyBag Properties { get; } = new PropertyBag(); }
                        public class PropertyBag { public void Set(string name, object value) { } }
                        public static class PropertyNames { public const string SkipReason = "SkipReason"; }
                    }
                    """, metadata));
            }

            if (framework.StartsWith("xUnit", StringComparison.Ordinal))
            {
                var skipUnless = framework.Contains("v3")
                    ? "public string Skip { get; set; } public string SkipUnless { get; set; } public System.Type SkipType { get; set; }"
                    : string.Empty;
                var theory = framework.Contains("v3")
                    ? "public class TheoryAttribute : FactAttribute { public TheoryAttribute(string sourceFilePath = \"\", int sourceLineNumber = 0) { } }"
                    : "public class TheoryAttribute : FactAttribute { }";
                var data = framework.Contains("v3")
                    ? """
                        namespace Xunit { public interface ITheoryDataRow { } public class TheoryDataRow : ITheoryDataRow { public TheoryDataRow(params object[] data) { } } }
                        namespace Xunit.v3
                        {
                            public interface IDataAttribute
                            {
                                bool? Explicit { get; } string Label { get; } string Skip { get; } System.Type SkipType { get; }
                                string SkipUnless { get; } string SkipWhen { get; } string TestDisplayName { get; } int? Timeout { get; } string[] Traits { get; }
                                System.Threading.Tasks.ValueTask<System.Collections.Generic.IReadOnlyCollection<Xunit.ITheoryDataRow>> GetData(System.Reflection.MethodInfo testMethod, Sdk.DisposalTracker disposalTracker);
                                bool SupportsDiscoveryEnumeration();
                            }
                        }
                        namespace Xunit.Sdk { public class DisposalTracker { } }
                        """
                    : string.Empty;
                metadata.Add(Stub($$"""
                    namespace Xunit
                    {
                        public class FactAttribute : System.Attribute { {{skipUnless}} }
                        public class TraitAttribute : System.Attribute { public TraitAttribute(string name, string value) { } }
                        {{theory}}
                    }
                    {{data}}
                    """, metadata));
            }

            if (framework == "TUnit")
            {
                metadata.Add(Stub("""
                    namespace TUnit.Core
                    {
                        public class TestAttribute : System.Attribute { }
                        public class CategoryAttribute : System.Attribute { public CategoryAttribute(string name) { } }
                        public class TestRegisteredContext { }
                        public class SkipAttribute : System.Attribute
                        {
                            public SkipAttribute(string reason) { }
                            public virtual System.Threading.Tasks.Task<bool> ShouldSkip(TestRegisteredContext context) =>
                                System.Threading.Tasks.Task.FromResult(false);
                        }
                    }
                    """, metadata));
            }

            var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
            var tree = CSharpSyntaxTree.ParseText(source, parseOptions);
            var compilation = CSharpCompilation.Create("Consumer", [tree], metadata, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var options = new Dictionary<string, string>
            {
                ["build_property.IsTestingPlatformApplication"] = "true",
                ["build_property.TargetFramework"] = "net10.0",
                ["build_property.BreakdanceDefaultTargetFramework"] = "net10.0",
            };

            var result = CSharpGeneratorDriver.Create([new BreakdanceBaselineGenerator().AsSourceGenerator()], parseOptions: parseOptions, optionsProvider: new OptionsProvider(options))
                .RunGeneratorsAndUpdateCompilation(compilation, out _, out _)
                .GetRunResult();

            return string.Concat(result.GeneratedTrees.Select(generated => generated.ToString()));
        }

        /// <summary>
        /// Compiles a stand-in for a test framework that declares only the types the generator detects.
        /// </summary>
        /// <param name="source">The C# source.</param>
        /// <param name="references">The references to compile it against.</param>
        /// <returns>A reference to the compiled assembly.</returns>
        private static MetadataReference Stub(string source, IEnumerable<MetadataReference> references)
        {
            using var stream = new MemoryStream();
            var tree = CSharpSyntaxTree.ParseText(source);
            var compilation = CSharpCompilation.Create("Stub", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var emit = compilation.Emit(stream);
            emit.Success.Should().BeTrue(string.Join(Environment.NewLine, emit.Diagnostics));
            return MetadataReference.CreateFromImage(stream.ToArray());
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Supplies analyzer config options from a dictionary of <c>build_property.*</c> keys.
        /// </summary>
        private sealed class OptionsProvider : AnalyzerConfigOptionsProvider
        {

            private readonly AnalyzerConfigOptions _options;

            public OptionsProvider(Dictionary<string, string> values) => _options = new Options(values);

            public override AnalyzerConfigOptions GlobalOptions => _options;

            public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _options;

            public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _options;

            private sealed class Options : AnalyzerConfigOptions
            {

                private readonly Dictionary<string, string> _values;

                public Options(Dictionary<string, string> values) => _values = values;

                public override bool TryGetValue(string key, out string value) => _values.TryGetValue(key, out value);

            }

        }

        #endregion

    }

}
