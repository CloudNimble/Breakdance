using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Emits a test for each assembly marked with <c>BreakdancePublicApi</c> that compares the assembly's live Public API
    /// surface report with its baseline, and fails when they differ.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A reference opts in with <c>&lt;ProjectReference Include="..." BreakdancePublicApi="Assembly" /&gt;</c>, which the
    /// Breakdance build integration passes to the generator as an <c>AdditionalFiles</c> item that keeps the metadata, or with
    /// <c>[BreakdancePublicApi&lt;T&gt;]</c> (<c>[BreakdancePublicApi(typeof(T))]</c> on .NET Framework) on a test class.
    /// </para>
    /// <para>
    /// The test is written for the one test framework the project references (MSTest, NUnit, TUnit, or xUnit) and asserts with
    /// FluentAssertions when the project references it, otherwise with the framework's own assertions. The report is written at
    /// compile time, from the reference's metadata, by <see cref="PublicApiReportWriter"/>, into the generated
    /// <c>BreakdancePublicApiReports</c> class that the test and the baseline writer both read. At run time the test reads the
    /// baseline with <c>PublicApiBaselineHelpers.ReadBaseline</c> from <c>Baselines/&lt;tfm&gt;/</c> in the output directory.
    /// </para>
    /// </remarks>
    [Generator(LanguageNames.CSharp)]
    public sealed class BreakdancePublicApiGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// The filter value that selects every type in the assembly.
        /// </summary>
        public const string AllTypesFilter = "Assembly";

        /// <summary>
        /// The <c>ProjectReference</c> (and <c>AdditionalFiles</c>) metadata that marks an assembly for a Public API test.
        /// </summary>
        public const string MetadataName = "BreakdancePublicApi";

        /// <summary>
        /// The analyzer config key the compiler passes <see cref="MetadataName"/> under, for each <c>AdditionalFiles</c> item.
        /// </summary>
        private const string AdditionalFilesMetadataKey = "build_metadata.AdditionalFiles." + MetadataName;

        /// <summary>
        /// The type whose presence in the compilation means FluentAssertions is referenced.
        /// </summary>
        private const string FluentAssertionsMarkerTypeName = "FluentAssertions.AssertionExtensions";

        /// <summary>
        /// The prefix of every hint name this generator adds.
        /// </summary>
        private const string HintNamePrefix = "BreakdancePublicApi.";

        /// <summary>
        /// The type whose presence in the compilation means MSTest is referenced.
        /// </summary>
        private const string MSTestMarkerTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute";

        /// <summary>
        /// The type whose presence in the compilation means NUnit is referenced.
        /// </summary>
        private const string NUnitMarkerTypeName = "NUnit.Framework.TestAttribute";

        /// <summary>
        /// The sentence every failure message ends with.
        /// </summary>
        private const string RegenerateHint = "If the change is intended, regenerate the baseline with 'dotnet test -p:BreakdanceGenerate=true'.";

        /// <summary>
        /// The hint name of the class that holds the Public API reports.
        /// </summary>
        private const string ReportsHintName = HintNamePrefix + "Reports.g.cs";

        /// <summary>
        /// The suffix of each generated MSTest, NUnit, or xUnit test class, after the assembly's identifier.
        /// </summary>
        private const string TestClassSuffix = "PublicApiTests";

        /// <summary>
        /// The type whose presence in the compilation means TUnit is referenced.
        /// </summary>
        private const string TUnitMarkerTypeName = "TUnit.Core.TestAttribute";

        /// <summary>
        /// The type of the list the TUnit test's marked assemblies are added to.
        /// </summary>
        private const string TUnitReferenceListType = "global::System.Collections.Generic.List<(string AssemblyFileName, string Filter, string TargetFramework)>";

        /// <summary>
        /// The hint name of the main-output half of the TUnit test.
        /// </summary>
        private const string TUnitReferencesHintName = HintNamePrefix + "TUnit.References.g.cs";

        /// <summary>
        /// The preprocessor symbol the build integration defines when a reference is marked and TUnit is referenced.
        /// </summary>
        private const string TUnitSymbol = "BREAKDANCE_PUBLICAPI_TUNIT";

        /// <summary>
        /// The partial class both halves of the TUnit test declare.
        /// </summary>
        private const string TUnitTestClassName = "BreakdancePublicApiTests";

        /// <summary>
        /// The hint name of the post-initialization half of the TUnit test.
        /// </summary>
        private const string TUnitTestHintName = HintNamePrefix + "TUnit.g.cs";

        /// <summary>
        /// The type whose presence in the compilation means xUnit is referenced.
        /// </summary>
        private const string XUnitMarkerTypeName = "Xunit.FactAttribute";

        /// <summary>
        /// The TUnit test, emitted as post-initialization output.
        /// </summary>
        /// <remarks>
        /// TUnit discovers tests with its own source generator, and post-initialization output is the only generated code another
        /// generator can see. That output cannot depend on the compilation, so it compiles only under <see cref="TUnitSymbol"/>,
        /// and the marked assemblies (and the FluentAssertions assertion) arrive through partial methods that the main output
        /// implements. A <c>partial void</c> method needs no implementation, so the test compiles whatever the main output emits.
        /// </remarks>
        private const string TUnitTestSource = $$"""
            // <auto-generated/>
            #if {{TUnitSymbol}}
            #nullable disable
            namespace {{BreakdanceNames.AssembliesNamespace}}
            {
                /// <summary>Verifies that the public API of each referenced assembly marked with BreakdancePublicApi matches its baseline.</summary>
                public partial class {{TUnitTestClassName}}
                {
                    /// <summary>Supplies one test case per marked assembly.</summary>
                    public static global::System.Collections.Generic.IEnumerable<global::System.Func<(string AssemblyFileName, string Filter, string TargetFramework)>> References()
                    {
                        var references = new {{TUnitReferenceListType}}();
                        AddReferences(references);
                        foreach (var reference in references)
                        {
                            yield return () => reference;
                        }
                    }

                    /// <summary>Compares the Public API surface report of a marked assembly, written at compile time, with its baseline.</summary>
                    [global::TUnit.Core.Test]
                    [global::TUnit.Core.MethodDataSource(nameof(References))]
                    public async global::System.Threading.Tasks.Task PublicApi_MatchesBaseline(string assemblyFileName, string filter, string targetFramework)
                    {
                        string report = null;
                        GetReport(assemblyFileName, ref report);
                        if (string.IsNullOrEmpty(report))
                        {
                            throw new global::System.InvalidOperationException("No Public API report was written for " + assemblyFileName + ": the project does not reference it (BREAK3001), or the filter '" + filter + "' selects no public type (BREAK3002).");
                        }

                        var baseline = {{BreakdanceNames.PublicApiBaselineHelpersTypeName}}.ReadBaseline(global::System.AppContext.BaseDirectory, targetFramework, assemblyFileName);
                        var asserted = false;
                        AssertWithFluentAssertions(report, baseline, assemblyFileName, targetFramework, ref asserted);
                        if (!asserted)
                        {
                            await global::TUnit.Assertions.Assert.That(report).IsEqualTo(baseline);
                        }
                    }

                    static partial void AddReferences({{TUnitReferenceListType}} references);

                    static partial void GetReport(string assemblyFileName, ref string report);

                    static partial void AssertWithFluentAssertions(string report, string baseline, string assemblyFileName, string targetFramework, ref bool asserted);
                }
            }
            #endif
            """;

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            context.RegisterPostInitializationOutput(static postInitialization => postInitialization.AddSource(TUnitTestHintName, TUnitTestSource));

            var references = CreateReferencesProvider(context);

            // The test frameworks, FluentAssertions and the reports come from the references and the markings, which change far
            // less often than the compilation (every edit). One compilation of the references alone answers all of them, runs
            // again only when a reference or a marking changes, and is never built in a project that marks nothing.
            var environment = references.Combine(context.MetadataReferencesProvider.Collect()).Select(static (input, cancellationToken) =>
            {
                var validReferences = SelectDistinctValid(input.Left);
                if (validReferences.IsEmpty)
                {
                    return (Frameworks: TestFramework.None, FluentAssertions: false, Reports: ImmutableArray<PublicApiReport>.Empty);
                }

                var referencesOnly = CSharpCompilation.Create(assemblyName: null, references: input.Right);
                return (
                    Frameworks: DetectTestFrameworks(referencesOnly),
                    FluentAssertions: HasType(referencesOnly, FluentAssertionsMarkerTypeName),
                    Reports: CreateReports(validReferences, referencesOnly, input.Right, cancellationToken));
            });

            var targetFramework = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) => BuildProperties.GetTargetFramework(provider.GlobalOptions));

            var tunitSymbolDefined = context.ParseOptionsProvider.Select(static (options, _) => options.PreprocessorSymbolNames.Contains(TUnitSymbol));

            context.RegisterSourceOutput(references.Combine(environment).Combine(targetFramework).Combine(tunitSymbolDefined), static (spc, input) =>
            {
                var (((markedReferences, (frameworks, fluentAssertions, publicApiReports)), tfm), tunitSymbol) = input;
                if (markedReferences.IsEmpty)
                {
                    return;
                }

                // BreakdancePublicApiAttributeAnalyzer reports malformed attribute filters at the attribute.
                foreach (var reference in markedReferences.Where(reference => !reference.IsFromAttribute))
                {
                    ReportInvalidFilter(spc, reference);
                }

                var validReferences = SelectDistinctValid(markedReferences);
                if (validReferences.IsEmpty)
                {
                    return;
                }

                // The baseline writers BreakdanceBaselineGenerator emits read the reports too, so they are added before any check
                // that stops the tests.
                foreach (var missing in publicApiReports.Where(report => report.Report is null))
                {
                    spc.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiAssemblyNotReferenced, Location.None, missing.AssemblyFileName));
                }

                // The writer returns an empty report when the filter selects no public type, which the test could only fail on.
                foreach (var empty in publicApiReports.Where(report => report.Report is { Length: 0 }))
                {
                    var filter = validReferences.First(reference => reference.AssemblyFileName == empty.AssemblyFileName).Filter;
                    spc.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiFilterSelectsNoType, Location.None, filter, empty.AssemblyFileName));
                }

                spc.AddSource(ReportsHintName, BuildReportsSource(publicApiReports));

                var assemblyNames = string.Join(", ", validReferences.Select(reference => reference.AssemblyFileName));
                if (frameworks == TestFramework.None)
                {
                    spc.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiNoTestFramework, Location.None, assemblyNames));
                    return;
                }

                if ((frameworks & (frameworks - 1)) != 0)
                {
                    spc.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiMultipleTestFrameworks, Location.None, assemblyNames, frameworks.ToString()));
                    return;
                }

                if (frameworks == TestFramework.TUnit)
                {
                    // The build integration defines the symbol only for marked ProjectReference items; MSBuild cannot see attributes.
                    if (!tunitSymbol)
                    {
                        spc.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiTUnitSymbolMissing, Location.None, assemblyNames));
                        return;
                    }

                    spc.AddSource(TUnitReferencesHintName, BuildTUnitReferencesSource(validReferences, tfm, fluentAssertions));
                    return;
                }

                foreach (var reference in validReferences)
                {
                    var className = GetIdentifier(reference.AssemblyFileName) + TestClassSuffix;
                    spc.AddSource($"{HintNamePrefix}{className}.g.cs", BuildTestSource(reference, className, tfm, frameworks, fluentAssertions));
                }
            });
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Reads the assemblies marked for a Public API test: references with <c>BreakdancePublicApi</c> metadata, which the
        /// build integration passes as <c>AdditionalFiles</c> items, then the assemblies named by <c>BreakdancePublicApi</c>
        /// attributes.
        /// </summary>
        /// <param name="context">The generator initialization context.</param>
        /// <returns>
        /// The marked references in that order, including those whose filter is malformed (see <see cref="ValidateFilter"/>).
        /// <see cref="SelectDistinctValid"/> reduces them to the ones that get a test and a writer.
        /// </returns>
        internal static IncrementalValueProvider<ImmutableArray<PublicApiReference>> CreateReferencesProvider(IncrementalGeneratorInitializationContext context)
        {
            var metadataReferences = context.AdditionalTextsProvider
                .Combine(context.AnalyzerConfigOptionsProvider)
                .Select(static (pair, _) => pair.Right.GetOptions(pair.Left).TryGetValue(AdditionalFilesMetadataKey, out var filter) && !string.IsNullOrEmpty(filter)
                    ? new PublicApiReference(Path.GetFileName(pair.Left.Path), filter, IsFromAttribute: false)
                    : (PublicApiReference?)null)
                .Where(static reference => reference is not null)
                .Select(static (reference, _) => reference!.Value)
                .Collect();

            var genericAttributeReferences = CreateAttributeReferencesProvider(context, PublicApiAttributes.GenericAttributeName);
            var nonGenericAttributeReferences = CreateAttributeReferencesProvider(context, PublicApiAttributes.NonGenericAttributeName);

            return metadataReferences
                .Combine(genericAttributeReferences)
                .Combine(nonGenericAttributeReferences)
                .Select(static (input, _) => input.Left.Left.AddRange(input.Left.Right).AddRange(input.Right));
        }

        /// <summary>
        /// Builds a C# identifier from an assembly file name: <c>My.Lib.dll</c> becomes <c>My_Lib</c>.
        /// </summary>
        /// <param name="assemblyFileName">The assembly's file name.</param>
        /// <returns>
        /// A valid C# identifier.
        /// </returns>
        internal static string GetIdentifier(string assemblyFileName)
        {
            var name = new string(Path.GetFileNameWithoutExtension(assemblyFileName).Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray());
            return (name.Length == 0 || char.IsDigit(name[0]) ? "_" : string.Empty) + name;
        }

        /// <summary>
        /// Determines whether a type with the given metadata name is visible to the compilation, in any referenced assembly.
        /// </summary>
        /// <param name="compilation">The compilation being generated for.</param>
        /// <param name="metadataName">The type's metadata name.</param>
        /// <returns>
        /// <see langword="true"/> if at least one such type exists; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// <c>GetTypeByMetadataName</c> returns <see langword="null"/> when two assemblies declare the type, so it is not used.
        /// </remarks>
        internal static bool HasType(Compilation compilation, string metadataName) =>
            !compilation.GetTypesByMetadataName(metadataName).IsEmpty;

        /// <summary>
        /// Formats a value as a C# verbatim string literal, for the source both generators emit.
        /// </summary>
        /// <param name="value">The value to quote.</param>
        /// <returns>
        /// The literal.
        /// </returns>
        internal static string Literal(string value) => "@\"" + value.Replace("\"", "\"\"") + "\"";

        /// <summary>
        /// Reduces the marked references to those that get a test and a baseline writer: the first one for each assembly,
        /// ignoring those whose filter is malformed.
        /// </summary>
        /// <param name="references">The marked references, in the order <see cref="CreateReferencesProvider"/> returns them.</param>
        /// <returns>
        /// One reference per assembly file name.
        /// </returns>
        /// <remarks>
        /// Both generators use this, so the baseline writer and the test always agree on the filter, even when an assembly is
        /// marked more than once: <c>ProjectReference</c> metadata wins over an attribute, and the first attribute over later ones.
        /// </remarks>
        internal static ImmutableArray<PublicApiReference> SelectDistinctValid(IEnumerable<PublicApiReference> references) =>
            references
                .Where(reference => ValidateFilter(reference.Filter) is null)
                .GroupBy(reference => reference.AssemblyFileName, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToImmutableArray();

        /// <summary>
        /// Checks a <c>BreakdancePublicApi</c> value.
        /// </summary>
        /// <param name="filter">The metadata value.</param>
        /// <returns>
        /// Why the value is malformed, or <see langword="null"/> when it is valid.
        /// </returns>
        internal static string? ValidateFilter(string filter)
        {
            if (string.IsNullOrWhiteSpace(filter))
            {
                return "the value is empty";
            }

            if (string.Equals(filter.Trim(), AllTypesFilter, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            foreach (var entry in filter.Split(',').Select(entry => entry.Trim()))
            {
                if (entry.Length == 0)
                {
                    return "it contains an empty entry";
                }

                var invalid = entry.FirstOrDefault(c => !(char.IsLetterOrDigit(c) || c is '_' or '.' or '*' or '+' or '`'));
                if (invalid != default)
                {
                    return $"the entry '{entry}' contains '{invalid}', which cannot appear in a type name";
                }
            }

            return null;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Builds the C# statement that fails the test when the report and the baseline differ.
        /// </summary>
        /// <param name="framework">The test framework the project references.</param>
        /// <param name="fluentAssertions">Whether the project references FluentAssertions.</param>
        /// <returns>
        /// The assertion statement.
        /// </returns>
        private static string BuildAssertion(TestFramework framework, bool fluentAssertions)
        {
            if (fluentAssertions)
            {
                return "global::FluentAssertions.AssertionExtensions.Should(report).Be(baseline, Because);";
            }

            return framework switch
            {
                TestFramework.MSTest => "global::Microsoft.VisualStudio.TestTools.UnitTesting.Assert.AreEqual(baseline, report, Message);",
                TestFramework.NUnit => "global::NUnit.Framework.Assert.That(report, global::NUnit.Framework.Is.EqualTo(baseline), Message);",
                _ => "global::Xunit.Assert.Equal(baseline, report);",
            };
        }

        /// <summary>
        /// Builds the class that holds each marked assembly's Public API report, one constant per assembly.
        /// </summary>
        /// <param name="reports">The reports.</param>
        /// <returns>
        /// The C# source.
        /// </returns>
        /// <remarks>
        /// The generated tests and the baseline writers <see cref="BreakdanceBaselineGenerator"/> emits read these constants, so the
        /// report is written once, at compile time, and nothing loads the assembly at run time.
        /// </remarks>
        private static string BuildReportsSource(ImmutableArray<PublicApiReport> reports)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable disable");
            sb.AppendLine($"namespace {BreakdanceNames.AssembliesNamespace}");
            sb.AppendLine("{");
            sb.AppendLine("    /// <summary>The Public API surface reports of the referenced assemblies marked with BreakdancePublicApi, written at compile time.</summary>");
            sb.AppendLine($"    internal static class {BreakdanceNames.PublicApiReportsClassName}");
            sb.AppendLine("    {");
            foreach (var report in reports)
            {
                sb.AppendLine($"        /// <summary>The report of {report.AssemblyFileName}, or null when the project does not reference it.</summary>");
                sb.AppendLine($"        internal const string {GetIdentifier(report.AssemblyFileName)} = {(report.Report is null ? "null" : Literal(report.Report))};");
            }

            sb.AppendLine("    }");
            sb.AppendLine("}");

            return sb.ToString();
        }

        /// <summary>
        /// Builds the generated test class for one marked reference.
        /// </summary>
        /// <param name="reference">The marked reference.</param>
        /// <param name="className">The generated class name.</param>
        /// <param name="targetFramework">The target framework being built.</param>
        /// <param name="framework">The test framework the project references: MSTest, NUnit, or xUnit.</param>
        /// <param name="fluentAssertions">Whether the project references FluentAssertions.</param>
        /// <returns>
        /// The C# source.
        /// </returns>
        /// <remarks>
        /// TUnit cannot discover this class; see <see cref="TUnitTestSource"/>.
        /// </remarks>
        private static string BuildTestSource(PublicApiReference reference, string className, string targetFramework, TestFramework framework, bool fluentAssertions)
        {
            var (classAttribute, methodAttribute) = framework switch
            {
                TestFramework.MSTest => ("[global::Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]", "[global::Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]"),
                TestFramework.NUnit => ("[global::NUnit.Framework.TestFixture]", "[global::NUnit.Framework.Test]"),
                _ => ((string?)null, "[global::Xunit.Fact]"),
            };

            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable disable");
            sb.AppendLine($"namespace {BreakdanceNames.AssembliesNamespace}");
            sb.AppendLine("{");
            sb.AppendLine($"    /// <summary>Verifies that the public API of {reference.AssemblyFileName} matches its baseline.</summary>");
            if (classAttribute is not null)
            {
                sb.AppendLine($"    {classAttribute}");
            }

            sb.AppendLine($"    public class {className}");
            sb.AppendLine("    {");
            sb.AppendLine($"        private const string AssemblyFileName = {Literal(reference.AssemblyFileName)};");
            sb.AppendLine($"        private const string Because = {Literal($"the public API of {reference.AssemblyFileName} must match its {targetFramework} baseline. {RegenerateHint}")};");
            sb.AppendLine($"        private const string Message = {Literal($"The public API of {reference.AssemblyFileName} differs from its {targetFramework} baseline. {RegenerateHint}")};");
            sb.AppendLine($"        private const string NoReport = {Literal($"No Public API report was written for {reference.AssemblyFileName}: the project does not reference it (BREAK3001), or the filter '{reference.Filter}' selects no public type (BREAK3002).")};");
            sb.AppendLine($"        private const string TargetFramework = {Literal(targetFramework)};");
            sb.AppendLine();
            sb.AppendLine($"        /// <summary>Compares the Public API surface report of {reference.AssemblyFileName}, written at compile time, with its baseline.</summary>");
            sb.AppendLine($"        {methodAttribute}");
            sb.AppendLine("        public void PublicApi_MatchesBaseline()");
            sb.AppendLine("        {");
            sb.AppendLine($"            var report = {BreakdanceNames.PublicApiReportsTypeName}.{GetIdentifier(reference.AssemblyFileName)};");
            sb.AppendLine("            if (string.IsNullOrEmpty(report))");
            sb.AppendLine("            {");
            sb.AppendLine("                throw new global::System.InvalidOperationException(NoReport);");
            sb.AppendLine("            }");
            sb.AppendLine();
            sb.AppendLine($"            var baseline = {BreakdanceNames.PublicApiBaselineHelpersTypeName}.ReadBaseline(global::System.AppContext.BaseDirectory, TargetFramework, AssemblyFileName);");
            sb.AppendLine($"            {BuildAssertion(framework, fluentAssertions)}");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            return sb.ToString();
        }

        /// <summary>
        /// Builds the main-output half of the TUnit test: the partial methods that supply the marked assemblies and, when
        /// FluentAssertions is referenced, the assertion.
        /// </summary>
        /// <param name="references">The marked references.</param>
        /// <param name="targetFramework">The target framework being built.</param>
        /// <param name="fluentAssertions">Whether the project references FluentAssertions.</param>
        /// <returns>
        /// The C# source, compiled only under the same symbol as <see cref="TUnitTestSource"/>.
        /// </returns>
        private static string BuildTUnitReferencesSource(IEnumerable<PublicApiReference> references, string targetFramework, bool fluentAssertions)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine($"#if {TUnitSymbol}");
            sb.AppendLine("#nullable disable");
            sb.AppendLine($"namespace {BreakdanceNames.AssembliesNamespace}");
            sb.AppendLine("{");
            sb.AppendLine($"    public partial class {TUnitTestClassName}");
            sb.AppendLine("    {");
            sb.AppendLine($"        static partial void AddReferences({TUnitReferenceListType} references)");
            sb.AppendLine("        {");
            foreach (var reference in references)
            {
                sb.AppendLine($"            references.Add(({Literal(reference.AssemblyFileName)}, {Literal(reference.Filter)}, {Literal(targetFramework)}));");
            }

            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        static partial void GetReport(string assemblyFileName, ref string report)");
            sb.AppendLine("        {");
            sb.AppendLine("            report = assemblyFileName switch");
            sb.AppendLine("            {");
            foreach (var reference in references)
            {
                sb.AppendLine($"                {Literal(reference.AssemblyFileName)} => {BreakdanceNames.PublicApiReportsTypeName}.{GetIdentifier(reference.AssemblyFileName)},");
            }

            sb.AppendLine("                _ => null,");
            sb.AppendLine("            };");
            sb.AppendLine("        }");

            if (fluentAssertions)
            {
                sb.AppendLine();
                sb.AppendLine("        static partial void AssertWithFluentAssertions(string report, string baseline, string assemblyFileName, string targetFramework, ref bool asserted)");
                sb.AppendLine("        {");
                sb.AppendLine($"            global::FluentAssertions.AssertionExtensions.Should(report).Be(baseline, \"the public API of \" + assemblyFileName + \" must match its \" + targetFramework + {Literal($" baseline. {RegenerateHint}")});");
                sb.AppendLine("            asserted = true;");
                sb.AppendLine("        }");
            }

            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine("#endif");

            return sb.ToString();
        }

        /// <summary>
        /// Reads the assemblies named by one form of the <c>BreakdancePublicApi</c> attribute.
        /// </summary>
        /// <param name="context">The generator initialization context.</param>
        /// <param name="attributeMetadataName">The metadata name of the generic or the non-generic attribute.</param>
        /// <returns>
        /// One reference per attribute whose type resolves.
        /// </returns>
        private static IncrementalValueProvider<ImmutableArray<PublicApiReference>> CreateAttributeReferencesProvider(IncrementalGeneratorInitializationContext context, string attributeMetadataName) =>
            context.SyntaxProvider.ForAttributeWithMetadataName(
                attributeMetadataName,
                static (_, _) => true,
                static (ctx, cancellationToken) =>
                {
                    // Usually one attribute per type; the builder is only created when one resolves.
                    ImmutableArray<PublicApiReference>.Builder? references = null;
                    foreach (var attribute in ctx.Attributes)
                    {
                        if (PublicApiAttributes.GetMarkedType(attribute, out _) is { } markedType)
                        {
                            (references ??= ImmutableArray.CreateBuilder<PublicApiReference>()).Add(PublicApiAttributes.Read(attribute, markedType, ctx.SemanticModel.Compilation));
                        }
                    }

                    return references?.ToImmutable() ?? ImmutableArray<PublicApiReference>.Empty;
                })
                .SelectMany(static (references, _) => references)
                .Collect();

        /// <summary>
        /// Writes the Public API report of each marked assembly from the project's references.
        /// </summary>
        /// <param name="references">The marked references, one per assembly.</param>
        /// <param name="referencesOnly">A compilation of the project's references alone, shared with the test framework lookups.</param>
        /// <param name="metadataReferences">The project's metadata references.</param>
        /// <param name="cancellationToken">Cancels the work when the compilation changes again.</param>
        /// <returns>
        /// One report per marked reference, in the same order.
        /// </returns>
        /// <remarks>
        /// An assembly is found by the file name of the reference the compiler loaded, which is how
        /// <see cref="PublicApiReference.AssemblyFileName"/> was found.
        /// </remarks>
        private static ImmutableArray<PublicApiReport> CreateReports(ImmutableArray<PublicApiReference> references, Compilation referencesOnly, ImmutableArray<MetadataReference> metadataReferences, System.Threading.CancellationToken cancellationToken)
        {
            var reports = ImmutableArray.CreateBuilder<PublicApiReport>(references.Length);

            foreach (var reference in references)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var metadataReference = metadataReferences.OfType<PortableExecutableReference>().FirstOrDefault(candidate =>
                    candidate.FilePath is { Length: > 0 } path && string.Equals(Path.GetFileName(path), reference.AssemblyFileName, StringComparison.OrdinalIgnoreCase));

                var report = metadataReference is not null && referencesOnly.GetAssemblyOrModuleSymbol(metadataReference) is IAssemblySymbol assembly
                    ? PublicApiReportWriter.Write(assembly, reference.AssemblyFileName, reference.Filter)
                    : null;

                reports.Add(new PublicApiReport(reference.AssemblyFileName, report));
            }

            return reports.MoveToImmutable();
        }

        /// <summary>
        /// Finds the supported test frameworks the compilation references.
        /// </summary>
        /// <param name="compilation">The compilation being generated for.</param>
        /// <returns>
        /// Every detected framework.
        /// </returns>
        private static TestFramework DetectTestFrameworks(Compilation compilation)
        {
            var frameworks = TestFramework.None;
            frameworks |= HasType(compilation, MSTestMarkerTypeName) ? TestFramework.MSTest : TestFramework.None;
            frameworks |= HasType(compilation, NUnitMarkerTypeName) ? TestFramework.NUnit : TestFramework.None;
            frameworks |= HasType(compilation, TUnitMarkerTypeName) ? TestFramework.TUnit : TestFramework.None;
            frameworks |= HasType(compilation, XUnitMarkerTypeName) ? TestFramework.XUnit : TestFramework.None;
            return frameworks;
        }

        /// <summary>
        /// Reports BREAK3000 when a reference's filter is malformed.
        /// </summary>
        /// <param name="context">The source production context.</param>
        /// <param name="reference">The marked reference.</param>
        private static void ReportInvalidFilter(SourceProductionContext context, PublicApiReference reference)
        {
            var problem = ValidateFilter(reference.Filter);
            if (problem is null)
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiFilterInvalid, Location.None, reference.Filter, reference.AssemblyFileName, problem));
        }

        #endregion

    }

}
