using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using CloudNimble.Breakdance.Assemblies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// A base class for testing Roslyn analyzers, code fixes and source generators with Microsoft.CodeAnalysis.Testing, in any test
    /// framework, without downloading reference assemblies or writing a test class per analyzer.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// public class NamingAnalyzerTests : BreakdanceRoslynTestBase
    /// {
    ///     [TestMethod]
    ///     public async Task Analyze_ReportsTheBadName()
    ///     {
    ///         var expected = new DiagnosticResult(NamingAnalyzer.Rule).WithLocation(0).WithArguments("Bad");
    ///         await CreateAnalyzerTest&lt;NamingAnalyzer&gt;("class {|#0:Bad|} { }", expected).RunAsync(CurrentTestContext.CancellationToken);
    ///     }
    ///
    ///     [TestMethod]
    ///     public void Generator_CachesAcrossAnEditThatDoesNotChangeItsInput()
    ///     {
    ///         VerifyGeneratorCaching(new NamesGenerator(), "class A { void M() { } }", "class A { void M() { int x = 1; } }", ["Names"]);
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// The factories return Microsoft's own test types, already given the references from <see cref="GetReferences"/> and the
    /// language version from <see cref="LanguageVersion"/>, so everything those types offer still works. Test classes derive from
    /// this class rather than from Microsoft's test types because those are one object per test run: they hold the code and the
    /// expected results, and are bound to one analyzer type. This class keeps no state between tests, so it is safe in frameworks
    /// that share one instance across tests that run in parallel, such as NUnit. Override <see cref="GetReferences"/> to add the
    /// assemblies the code under test needs, once, for every test in the class.
    /// </remarks>
    public abstract class BreakdanceRoslynTestBase : BreakdanceTestBase
    {

        #region Fields

        /// <summary>
        /// The name of the assembly <see cref="RunGenerator"/> and <see cref="VerifyGeneratorCaching"/> compile, which is the name
        /// Microsoft.CodeAnalysis.Testing gives its projects.
        /// </summary>
        public const string AssemblyName = "TestProject";

        /// <summary>
        /// The language name that tells editors to highlight a string as C# test code, with markup.
        /// </summary>
        private const string CSharpTestSyntax = "C#-test";

        private static readonly Lazy<ImmutableArray<MetadataReference>> _runtimeReferences = new(LoadRuntimeReferences);

        #endregion

        #region Properties

        /// <summary>
        /// The C# version every test compiles with. Defaults to <see cref="LanguageVersion.Latest"/>.
        /// </summary>
        /// <remarks>
        /// Override it to change the version for a whole class. To change it for one Microsoft.CodeAnalysis.Testing test, call
        /// <see cref="Roslyn_AnalyzerTestExtensions.SetLanguageVersion"/> on the test.
        /// </remarks>
        public virtual LanguageVersion LanguageVersion => LanguageVersion.Latest;

        /// <summary>
        /// The assemblies of the shared framework the tests run on, as metadata references.
        /// </summary>
        /// <remarks>
        /// They are read from the running runtime's folder, once per process, so no test downloads a reference assembly package.
        /// Only the shared framework is included: the test host's own dependencies, such as the test framework and Roslyn, are not.
        /// </remarks>
        public static ImmutableArray<MetadataReference> RuntimeReferences => _runtimeReferences.Value;

        #endregion

        #region Public Methods

        /// <summary>
        /// Gives a Microsoft.CodeAnalysis.Testing test the references from <see cref="GetReferences"/> and the language version
        /// from <see cref="LanguageVersion"/>. Every factory in this class calls it.
        /// </summary>
        /// <param name="test">The test to configure.</param>
        /// <remarks>
        /// Override it to apply other settings to every test in a class, and call the base method first.
        /// </remarks>
        public virtual void ConfigureTest(AnalyzerTest<DefaultVerifier> test)
        {
            ArgumentNullException.ThrowIfNull(test);

            // An empty set: the references come from the running runtime instead of a downloaded package.
            test.ReferenceAssemblies = new ReferenceAssemblies($"net{Environment.Version.Major}.{Environment.Version.Minor}");
            test.TestState.AdditionalReferences.AddRange(GetReferences());
            test.SetLanguageVersion(LanguageVersion);
        }

        /// <summary>
        /// Creates a test that runs an analyzer on <paramref name="source"/> and expects exactly the given diagnostics.
        /// </summary>
        /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
        /// <param name="source">The code to analyze, with markup such as <c>{|#0:name|}</c> for the expected locations.</param>
        /// <param name="expected">The diagnostics the analyzer must report.</param>
        /// <returns>The configured test. Add other files or settings, then call <c>RunAsync</c>.</returns>
        public CSharpAnalyzerTest<TAnalyzer, DefaultVerifier> CreateAnalyzerTest<TAnalyzer>([StringSyntax(CSharpTestSyntax)] string source, params DiagnosticResult[] expected)
            where TAnalyzer : DiagnosticAnalyzer, new()
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(expected);

            var test = new CSharpAnalyzerTest<TAnalyzer, DefaultVerifier> { TestCode = source };
            test.ExpectedDiagnostics.AddRange(expected);
            ConfigureTest(test);
            return test;
        }

        /// <summary>
        /// Creates a test that runs an analyzer on <paramref name="source"/>, expects the given diagnostics, applies the code fix to
        /// them, and expects <paramref name="fixedSource"/>.
        /// </summary>
        /// <typeparam name="TAnalyzer">The analyzer that reports the diagnostics.</typeparam>
        /// <typeparam name="TCodeFix">The code fix under test.</typeparam>
        /// <param name="source">The code before the fix, with markup for the expected locations.</param>
        /// <param name="fixedSource">The code after the fix.</param>
        /// <param name="expected">The diagnostics the analyzer must report before the fix.</param>
        /// <returns>The configured test. Add other files to <c>TestState</c> and <c>FixedState</c>, then call <c>RunAsync</c>.</returns>
        public CSharpCodeFixTest<TAnalyzer, TCodeFix, DefaultVerifier> CreateCodeFixTest<TAnalyzer, TCodeFix>(
            [StringSyntax(CSharpTestSyntax)] string source,
            [StringSyntax(CSharpTestSyntax)] string fixedSource,
            params DiagnosticResult[] expected)
            where TAnalyzer : DiagnosticAnalyzer, new()
            where TCodeFix : CodeFixProvider, new()
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(fixedSource);
            ArgumentNullException.ThrowIfNull(expected);

            var test = new CSharpCodeFixTest<TAnalyzer, TCodeFix, DefaultVerifier> { TestCode = source, FixedCode = fixedSource };
            test.ExpectedDiagnostics.AddRange(expected);
            ConfigureTest(test);
            return test;
        }

        /// <summary>
        /// Creates a test that runs a source generator on <paramref name="source"/> and compares its output with the files added to
        /// <c>TestState.GeneratedSources</c>.
        /// </summary>
        /// <typeparam name="TGenerator">The generator under test.</typeparam>
        /// <param name="source">The code to run the generator on.</param>
        /// <returns>The configured test. Add the expected generated files, then call <c>RunAsync</c>.</returns>
        /// <remarks>
        /// To read the generated files instead of listing them in advance, use <see cref="RunGenerator"/>.
        /// </remarks>
        public CSharpSourceGeneratorTest<TGenerator, DefaultVerifier> CreateGeneratorTest<TGenerator>([StringSyntax(CSharpTestSyntax)] string source)
            where TGenerator : new()
        {
            ArgumentNullException.ThrowIfNull(source);

            var test = new CSharpSourceGeneratorTest<TGenerator, DefaultVerifier> { TestCode = source };
            ConfigureTest(test);
            return test;
        }

        /// <summary>
        /// Gets the references every compilation in the class is given. Defaults to <see cref="RuntimeReferences"/>.
        /// </summary>
        /// <returns>The metadata references.</returns>
        /// <example>
        /// <code>
        /// public override IEnumerable&lt;MetadataReference&gt; GetReferences() =>
        ///     base.GetReferences().Append(MetadataReference.CreateFromFile(typeof(MyLibraryType).Assembly.Location));
        /// </code>
        /// </example>
        public virtual IEnumerable<MetadataReference> GetReferences()
        {
            return RuntimeReferences;
        }

        /// <summary>
        /// Runs a source generator on <paramref name="source"/> and returns what it produced.
        /// </summary>
        /// <param name="generator">The generator under test.</param>
        /// <param name="source">The code to run the generator on. Empty for none.</param>
        /// <param name="buildProperties">The MSBuild properties the generator reads, by name without the <c>build_property.</c> prefix.</param>
        /// <returns>The run's result: each generator's sources, diagnostics, and tracked steps.</returns>
        /// <exception cref="InvalidOperationException">The generator threw. The exception it threw is the inner exception.</exception>
        /// <example>
        /// <code>
        /// var result = RunGenerator(new MyGenerator(), "partial class A { }", new Dictionary&lt;string, string&gt; { ["RootNamespace"] = "MyApp" });
        /// var source = result.Results.Single().GeneratedSources.Single(generated => generated.HintName == "A.g.cs").SourceText.ToString();
        /// </code>
        /// </example>
        /// <remarks>
        /// The compiler turns a generator's exception into a warning and drops its output, so a test that compares the output sees only
        /// missing files. This method reports the exception instead.
        /// </remarks>
        public GeneratorDriverRunResult RunGenerator(IIncrementalGenerator generator, [StringSyntax(CSharpTestSyntax)] string source, IReadOnlyDictionary<string, string> buildProperties = null)
        {
            ArgumentNullException.ThrowIfNull(generator);
            ArgumentNullException.ThrowIfNull(source);

            var result = CreateDriver(generator, buildProperties).RunGenerators(CreateCompilation(source)).GetRunResult();
            ThrowIfGeneratorFailed(result);
            return result;
        }

        /// <summary>
        /// Verifies that a source generator reuses its cached work when <paramref name="source"/> is edited to
        /// <paramref name="editedSource"/>.
        /// </summary>
        /// <param name="generator">The generator under test.</param>
        /// <param name="source">The code the generator first runs on.</param>
        /// <param name="editedSource">The same code after an edit that must not change the generator's input, such as a method body.</param>
        /// <param name="trackingNames">The steps, named with <c>WithTrackingName</c>, whose outputs must be cached. Every output step is checked as well.</param>
        /// <param name="buildProperties">The MSBuild properties the generator reads, by name without the <c>build_property.</c> prefix.</param>
        /// <exception cref="InvalidOperationException">The generator threw, a named step does not exist, the generator registered no output, or an output was recomputed.</exception>
        /// <remarks>
        /// A step passes when each of its outputs is <see cref="IncrementalStepRunReason.Cached"/> or
        /// <see cref="IncrementalStepRunReason.Unchanged"/> on the second run. A step that carries a <c>Compilation</c>, a symbol or a
        /// syntax node is recomputed on every edit, and fails.
        /// </remarks>
        public void VerifyGeneratorCaching(
            IIncrementalGenerator generator,
            [StringSyntax(CSharpTestSyntax)] string source,
            [StringSyntax(CSharpTestSyntax)] string editedSource,
            string[] trackingNames = null,
            IReadOnlyDictionary<string, string> buildProperties = null)
        {
            ArgumentNullException.ThrowIfNull(generator);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            ArgumentException.ThrowIfNullOrWhiteSpace(editedSource);

            var compilation = CreateCompilation(source);
            var driver = CreateDriver(generator, buildProperties).RunGenerators(compilation);
            ThrowIfGeneratorFailed(driver.GetRunResult());

            var edited = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(editedSource, CreateParseOptions()));
            var result = driver.RunGenerators(edited).GetRunResult();
            ThrowIfGeneratorFailed(result);

            var run = result.Results.Single();
            var failures = new List<string>();
            foreach (var name in trackingNames ?? [])
            {
                if (run.TrackedSteps.TryGetValue(name, out var steps))
                {
                    failures.AddRange(DescribeRecomputedOutputs(name, steps));
                }
                else
                {
                    failures.Add($"No step is named '{name}'. Name it with WithTrackingName(\"{name}\").");
                }
            }

            if (run.TrackedOutputSteps.Count == 0)
            {
                failures.Add("The generator registered no output.");
            }

            foreach (var (name, steps) in run.TrackedOutputSteps)
            {
                failures.AddRange(DescribeRecomputedOutputs(name, steps));
            }

            if (failures.Count > 0)
            {
                throw new InvalidOperationException(
                    $"The generator '{generator.GetType().Name}' did not reuse its cached work after the edit:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Compiles <paramref name="source"/> with <see cref="GetReferences"/> and <see cref="LanguageVersion"/>.
        /// </summary>
        /// <param name="source">The code. Empty for no syntax trees.</param>
        /// <returns>The compilation.</returns>
        private CSharpCompilation CreateCompilation(string source)
        {
            SyntaxTree[] trees = string.IsNullOrWhiteSpace(source) ? [] : [CSharpSyntaxTree.ParseText(source, CreateParseOptions())];
            return CSharpCompilation.Create(AssemblyName, trees, GetReferences(), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        }

        /// <summary>
        /// Creates a driver for one generator that tracks every step, so cached work can be inspected.
        /// </summary>
        /// <param name="generator">The generator.</param>
        /// <param name="buildProperties">The MSBuild properties the generator reads.</param>
        /// <returns>The driver.</returns>
        private GeneratorDriver CreateDriver(IIncrementalGenerator generator, IReadOnlyDictionary<string, string> buildProperties)
        {
            return CSharpGeneratorDriver.Create(
                [generator.AsSourceGenerator()],
                parseOptions: CreateParseOptions(),
                optionsProvider: new BuildPropertyOptionsProvider(buildProperties),
                driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        }

        /// <summary>
        /// Creates the parse options for <see cref="LanguageVersion"/>.
        /// </summary>
        /// <returns>The parse options.</returns>
        private CSharpParseOptions CreateParseOptions()
        {
            return new CSharpParseOptions(LanguageVersion);
        }

        /// <summary>
        /// Describes each output of a step that was recomputed rather than reused.
        /// </summary>
        /// <param name="name">The step's name.</param>
        /// <param name="steps">The step's runs.</param>
        /// <returns>One line per recomputed output.</returns>
        private static IEnumerable<string> DescribeRecomputedOutputs(string name, ImmutableArray<IncrementalGeneratorRunStep> steps)
        {
            return steps.SelectMany(step => step.Outputs)
                .Where(output => output.Reason is not (IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged))
                .Select(output => $"- '{name}' output was {output.Reason}: {output.Value}");
        }

        /// <summary>
        /// Reads the assemblies of the shared framework from the running runtime's folder.
        /// </summary>
        /// <returns>The metadata references.</returns>
        private static ImmutableArray<MetadataReference> LoadRuntimeReferences()
        {
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
            return [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Where(path => string.Equals(Path.GetDirectoryName(path), runtime, StringComparison.OrdinalIgnoreCase))
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
        }

        /// <summary>
        /// Throws if a generator threw during the run.
        /// </summary>
        /// <param name="result">The run's result.</param>
        /// <exception cref="InvalidOperationException">A generator threw. The exception it threw is the inner exception.</exception>
        private static void ThrowIfGeneratorFailed(GeneratorDriverRunResult result)
        {
            if (result.Results.FirstOrDefault(run => run.Exception is not null) is { Exception: { } exception } failed)
            {
                throw new InvalidOperationException(
                    $"The generator '{failed.Generator.GetGeneratorType().Name}' threw {exception.GetType().Name}: {exception.Message}", exception);
            }
        }

        #endregion

    }

}
