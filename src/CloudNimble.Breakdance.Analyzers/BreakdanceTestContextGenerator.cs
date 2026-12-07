using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static CloudNimble.Breakdance.Analyzers.BreakdancePublicApiGenerator;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Generates <c>CurrentTestContext</c>, the current test's context typed to the project's test framework, and a
    /// <c>LogAndReturnMessageContentAsync</c> extension on it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>CurrentTestContext</c> is imported with <c>global using static</c>, so every file in the test project reaches it by name,
    /// whatever its class derives from. It returns MSTest's <c>TestContext</c>, NUnit's <c>TestContext</c>, xUnit v3's
    /// <c>ITestContext</c> or TUnit's <c>TestContext</c>. The extension is <c>Assemblies_TestContextExtensions</c> in the context
    /// type's namespace, which test files already import.
    /// </para>
    /// <para>
    /// NUnit, xUnit v3 and TUnit keep the current test in an <c>AsyncLocal</c> of their own, which the property reads. MSTest has
    /// none, so a generated <c>[GlobalTestInitialize]</c> hook stores each test's context. MSTest calls that hook only in the test
    /// assembly, and only when it is a public static method of a public static <c>[TestClass]</c>.
    /// </para>
    /// <para>
    /// Nothing is generated when the project references no supported framework, more than one, or xUnit v2, which has no
    /// current-test API. The extension is left out while <c>Breakdance.Extensions.MSTest2</c>, whose method has the same
    /// signature, is referenced.
    /// </para>
    /// </remarks>
    [Generator(LanguageNames.CSharp)]
    public sealed class BreakdanceTestContextGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// The name of the generated property that returns the current test's context.
        /// </summary>
        public const string PropertyName = "CurrentTestContext";

        /// <summary>
        /// The generated class that holds the logging extension, named by the extension rule in <c>CLAUDE.md</c> after the last part
        /// of <see cref="BreakdanceNames.AssembliesNamespace"/> and the type it extends.
        /// </summary>
        private const string ExtensionsClassName = "Assemblies_TestContextExtensions";

        /// <summary>
        /// The type the logging extension takes.
        /// </summary>
        private const string HttpResponseMessageTypeName = "System.Net.Http.HttpResponseMessage";

        /// <summary>
        /// The class of the obsolete logging extension in <c>Breakdance.Extensions.MSTest2</c>.
        /// </summary>
        private const string LegacyExtensionsTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.Breakdance_MsTest2_TestContextExtensions";

        /// <summary>
        /// The MSTest hook that stores each test's context.
        /// </summary>
        private const string MSTestHook = """

                /// <summary>
                /// Stores each test's context for CurrentTestContext; MSTest calls these around every test.
                /// </summary>
                [global::Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
                public static class BreakdanceTestContextHook
                {
                    /// <summary>
                    /// Stores the context of the test that is about to run.
                    /// </summary>
                    /// <param name="context">The test's context.</param>
                    [global::Microsoft.VisualStudio.TestTools.UnitTesting.GlobalTestInitialize]
                    public static void Initialize(global::Microsoft.VisualStudio.TestTools.UnitTesting.TestContext context) => BreakdanceTestContext.Set(context);

                    /// <summary>
                    /// Clears the context of the test that has finished.
                    /// </summary>
                    /// <param name="context">The test's context.</param>
                    [global::Microsoft.VisualStudio.TestTools.UnitTesting.GlobalTestCleanup]
                    public static void Cleanup(global::Microsoft.VisualStudio.TestTools.UnitTesting.TestContext context) => BreakdanceTestContext.Set(null);
                }
            """;

        /// <summary>
        /// Each supported framework and the type that marks it, which is the one the generated code uses, so MSTest before 3.10
        /// and xUnit v2 are not detected.
        /// </summary>
        private static readonly (string Framework, string MarkerTypeName)[] Frameworks =
        [
            ("MSTest", "Microsoft.VisualStudio.TestTools.UnitTesting.GlobalTestInitializeAttribute"),
            ("NUnit", "NUnit.Framework.TestContext"),
            ("TUnit", "TUnit.Core.TestContext"),
            ("xUnit", "Xunit.TestContext"),
        ];

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // A compilation of the references alone answers the lookups and changes only when a reference does.
            var input = context.MetadataReferencesProvider.Collect().Select(static (references, _) =>
            {
                var compilation = CSharpCompilation.Create(assemblyName: null, references: references);
                var found = Frameworks
                    .Where(framework => HasType(compilation, framework.MarkerTypeName))
                    .Select(framework => framework.Framework)
                    .ToArray();
                var log = HasType(compilation, HttpResponseMessageTypeName) && !HasType(compilation, LegacyExtensionsTypeName);

                return (Framework: found.Length == 1 ? found[0] : null, Log: log);
            });

            context.RegisterSourceOutput(input, static (spc, input) =>
            {
                if (input.Framework is null)
                {
                    return;
                }

                spc.AddSource("BreakdanceTestContext.g.cs", BuildAccessorSource(input.Framework));
                if (input.Log)
                {
                    spc.AddSource("TestContextExtensions.g.cs", BuildExtensionsSource(input.Framework));
                }
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Builds the accessor class, and for MSTest the hook that feeds it.
        /// </summary>
        /// <param name="framework">The project's one test framework.</param>
        /// <returns>
        /// The C# source.
        /// </returns>
        private static string BuildAccessorSource(string framework)
        {
            var (type, current, _, _) = Describe(framework);
            var store = framework != "MSTest" ? string.Empty : $$"""

                        private static readonly global::System.Threading.AsyncLocal<{{type}}?> current = new();

                        internal static void Set({{type}}? context) => current.Value = context;
                """;

            return $$"""
                // <auto-generated/>
                #nullable enable
                global using static {{BreakdanceNames.AssembliesNamespace}}.BreakdanceTestContext;

                namespace {{BreakdanceNames.AssembliesNamespace}}
                {
                    /// <summary>
                    /// Gives every class in the test project the current test's context.
                    /// </summary>
                    internal static class BreakdanceTestContext
                    {{{store}}
                        /// <summary>
                        /// Gets the context of the test that is running.
                        /// </summary>
                        public static {{type}} {{PropertyName}} => {{current}};
                    }{{(framework == "MSTest" ? MSTestHook : string.Empty)}}
                }
                """;
        }

        /// <summary>
        /// Builds the logging extension on the framework's test context.
        /// </summary>
        /// <param name="framework">The project's one test framework.</param>
        /// <returns>
        /// The C# source.
        /// </returns>
        /// <remarks>
        /// The class follows the extension rule in <c>CLAUDE.md</c>: <c>[LastNamespace]_[ClassExtending]Extensions</c>, in the
        /// namespace of the type it extends, so every file that imports the framework sees the method. The MSTest signature is the
        /// one <c>Breakdance.Extensions.MSTest2</c> shipped, so its calls compile unchanged once that package is removed.
        /// </remarks>
        private static string BuildExtensionsSource(string framework)
        {
            var (type, _, writeLine, extendedNamespace) = Describe(framework);

            return $$"""
                // <auto-generated/>
                #nullable enable
                namespace {{extendedNamespace}}
                {
                    /// <summary>
                    /// Logs HTTP responses to the current test's output; generated by Breakdance.
                    /// </summary>
                    internal static class {{ExtensionsClassName}}
                    {
                        /// <summary>
                        /// Writes a response's content to the test's output and returns it, so a test can log a response before it
                        /// fails on the status code.
                        /// </summary>
                        /// <param name="testContext">The test's context.</param>
                        /// <param name="message">The response to log.</param>
                        /// <param name="nullIsExpected">Whether the response is expected to have no content.</param>
                        /// <returns>The content, or an empty string when there is none.</returns>
                        public static async global::System.Threading.Tasks.Task<string> LogAndReturnMessageContentAsync(this {{type}} testContext, global::System.Net.Http.HttpResponseMessage message, bool nullIsExpected = false)
                        {
                            if (testContext is null)
                            {
                                throw new global::System.ArgumentNullException(nameof(testContext));
                            }

                            if (message is null)
                            {
                                throw new global::System.ArgumentNullException(nameof(message));
                            }

                            var content = message.Content is null ? null : await message.Content.ReadAsStringAsync().ConfigureAwait(false);
                            {{writeLine}}(content ?? $"HttpRequestMessage.Content was null. This {(nullIsExpected ? "is" : "is not")} expected.");
                            return content ?? string.Empty;
                        }
                    }
                }
                """;
        }

        /// <summary>
        /// Describes a framework's test context for the generated code.
        /// </summary>
        /// <param name="framework">The project's one test framework.</param>
        /// <returns>
        /// The context's fully qualified type, the expression that reads the current one, the method that writes to the test's
        /// output, and the context type's namespace.
        /// </returns>
        private static (string Type, string Current, string WriteLine, string Namespace) Describe(string framework)
        {
            const string NoCurrentTest = " ?? throw new global::System.InvalidOperationException(\"There is no current test.\")";
            return framework switch
            {
                "MSTest" => ("global::Microsoft.VisualStudio.TestTools.UnitTesting.TestContext", "current.Value" + NoCurrentTest, "testContext.WriteLine", "Microsoft.VisualStudio.TestTools.UnitTesting"),
                "NUnit" => ("global::NUnit.Framework.TestContext", "global::NUnit.Framework.TestContext.CurrentContext", "global::NUnit.Framework.TestContext.Out.WriteLine", "NUnit.Framework"),
                "xUnit" => ("global::Xunit.ITestContext", "global::Xunit.TestContext.Current", "testContext.TestOutputHelper?.WriteLine", "Xunit"),
                _ => ("global::TUnit.Core.TestContext", "global::TUnit.Core.TestContext.Current" + NoCurrentTest, "testContext.Output.WriteLine", "TUnit.Core"),
            };
        }

        #endregion

    }

}
