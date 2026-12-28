using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static CloudNimble.Breakdance.Analyzers.BaselineMethodTarget;
using static CloudNimble.Breakdance.Analyzers.BreakdancePublicApiGenerator;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Emits the code that runs a test project's baseline generators in the project's own process, on the runtime of the
    /// target framework being built.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every build gets <c>CloudNimble.Breakdance.Assemblies.BreakdanceBaselines</c>, which calls each <c>[BreakdanceBaseline]</c> method
    /// (and each method marked with the obsolete <c>[BreakdanceManifestGenerator]</c>) directly. Methods that are not per-TFM
    /// are called only in the build for the default target framework (<see cref="DefaultTargetFrameworkResolver"/>).
    /// The platform decides how the generators are started:
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     <description>
    ///     Microsoft.Testing.Platform projects get <c>BreakdanceForMtp</c>, which registers the
    ///     <c>--breakdance-generate</c> option. The Breakdance.Assemblies build integration points a
    ///     <c>TestingPlatformBuilderHook</c> item at it.
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///     VSTest projects get <c>BreakdanceEntryPoint.Main</c> when the build integration took over the entry point
    ///     (<c>BreakdanceEnabled</c>). It handles <c>--breakdance-generate</c> and otherwise forwards to the project's own
    ///     entry point.
    ///     </description>
    ///   </item>
    /// </list>
    /// </remarks>
    [Generator(LanguageNames.CSharp)]
    public sealed class BreakdanceBaselineGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// The metadata name of the attribute that marks a baseline generator method.
        /// </summary>
        public const string BaselineAttributeName = BreakdanceNames.AssembliesNamespace + "." + BaselineAttributeShortName + "Attribute";

        /// <summary>
        /// The fully qualified name of the generated VSTest entry point, which the build integration sets as StartupObject.
        /// </summary>
        public const string EntryPointTypeName = BreakdanceNames.AssembliesNamespace + "." + EntryPointClassName;

        /// <summary>
        /// The command-line argument that runs the baseline generators instead of the tests.
        /// </summary>
        public const string GenerateArgument = "--breakdance-generate";

        /// <summary>
        /// The metadata name of the obsolete attribute that marks a baseline generator method; treated as <c>PerTfm = false</c>.
        /// </summary>
        public const string ManifestGeneratorAttributeName = BreakdanceNames.AssembliesNamespace + ".BreakdanceManifestGeneratorAttribute";

        /// <summary>
        /// The name <c>BreakdanceBaselineAttribute</c> is written with in generated code, without the <c>Attribute</c> suffix.
        /// </summary>
        private const string BaselineAttributeShortName = "BreakdanceBaseline";

        /// <summary>
        /// The generated class that runs every baseline generator.
        /// </summary>
        private const string BaselinesClassName = "BreakdanceBaselines";

        /// <summary>
        /// The hint name of the generated skip/condition attributes.
        /// </summary>
        private const string AttributesHintName = "BreakdanceGenerate.Attributes.g.cs";

        /// <summary>
        /// The hint name of the generated <c>[BreakdanceBaselineTest]</c> attribute for MSTest, NUnit, and xUnit.
        /// </summary>
        private const string BaselineTestHintName = "BreakdanceBaselineTest.g.cs";

        /// <summary>
        /// The generated test attribute that injects the compilation's target framework into a <c>tfm</c> parameter.
        /// </summary>
        private const string BaselineTestAttributeClassName = "BreakdanceBaselineTestAttribute";

        /// <summary>
        /// The hint name of the TUnit <c>[BreakdanceBaselineTest]</c> attribute, which is post-initialization output.
        /// </summary>
        private const string TUnitBaselineTestHintName = "BreakdanceBaselineTest.TUnit.g.cs";

        /// <summary>
        /// The preprocessor symbol the build integration defines when TUnit.Core is referenced.
        /// </summary>
        private const string TUnitSymbol = "BREAKDANCE_TUNIT";

        /// <summary>
        /// The hint name of the generated source.
        /// </summary>
        private const string BaselinesHintName = BaselinesClassName + ".g.cs";

        /// <summary>
        /// The generated class whose Main becomes the StartupObject of a VSTest project.
        /// </summary>
        private const string EntryPointClassName = "BreakdanceEntryPoint";

        /// <summary>
        /// The generated method that runs every baseline generator and returns the process exit code.
        /// </summary>
        private const string GenerateBaselinesMethodName = "GenerateBaselinesAsync";

        /// <summary>
        /// The name of a C# entry point method.
        /// </summary>
        private const string MainMethodName = "Main";

        /// <summary>
        /// The name of the <c>BreakdanceBaselineAttribute</c> property that runs a method for every target framework.
        /// </summary>
        private const string PerTfmPropertyName = "PerTfm";

        /// <summary>
        /// The Public API baseline writer method. The wrapper is <see cref="WrapperMethodPrefix"/> plus this name.
        /// </summary>
        private const string PublicApiWriterMethodName = "Baselines_PublicApi";

        /// <summary>
        /// The hint name of the Public API baseline writer.
        /// </summary>
        private const string PublicApiWritersHintName = "BreakdancePublicApi.Generate.g.cs";

        /// <summary>
        /// The name of the empty Main that Microsoft.NET.Test.Sdk generates; VSTest never calls it, so it is never forwarded to.
        /// </summary>
        private const string TestSdkProgramTypeName = "AutoGeneratedProgram";

        /// <summary>
        /// The name prefix of the Microsoft.Testing.Platform assemblies, which must be 2.0 or later (BREAK0100).
        /// </summary>
        private const string TestingPlatformAssemblyPrefix = "Microsoft.Testing.";

        /// <summary>
        /// The name the compiler gives the Main it generates for top-level statements.
        /// </summary>
        private const string TopLevelMainMethodName = "<Main>$";

        /// <summary>
        /// The class the compiler puts the top-level statements' Main in.
        /// </summary>
        private const string TopLevelProgramTypeName = "Program";

        /// <summary>
        /// The prefix of each generated wrapper test method.
        /// </summary>
        private const string WrapperMethodPrefix = "__BreakdanceGenerate_";

        /// <summary>
        /// The suffix of a generated peer type that holds wrapper tests.
        /// </summary>
        private const string WrapperTypeSuffix = "_BreakdanceGenerate";

        /// <summary>
        /// The hint name of the generated wrapper tests.
        /// </summary>
        private const string WrappersHintName = "BreakdanceGenerate.Wrappers.g.cs";

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // TUnit's generator sees only post-initialization output, so the IDataSourceAttribute type has to exist
            // before that generator runs. The symbol is defined when TUnit.Core is referenced.
            context.RegisterPostInitializationOutput(static postInitialization =>
                postInitialization.AddSource(TUnitBaselineTestHintName, BuildTUnitBaselineTestAttributeSource()));

            // Methods the generated code cannot call are dropped here; BreakdanceBaselineAnalyzer reports them (BREAK1000, BREAK1100, BREAK1101).
            var baselineMethods = context.SyntaxProvider.ForAttributeWithMetadataName(
                BaselineAttributeName,
                static (_, _) => true,
                static (ctx, _) => DescribeGenerator((IMethodSymbol)ctx.TargetSymbol, ReadPerTfm(ctx.Attributes)))
                .Where(static call => call is not null)
                .Select(static (call, _) => call!.Value)
                .Collect();

            var manifestGeneratorMethods = context.SyntaxProvider.ForAttributeWithMetadataName(
                ManifestGeneratorAttributeName,
                static (_, _) => true,
                static (ctx, _) => DescribeGenerator((IMethodSymbol)ctx.TargetSymbol, perTfm: false))
                .Where(static call => call is not null)
                .Select(static (call, _) => call!.Value)
                .Collect();

            var methods = baselineMethods.Combine(manifestGeneratorMethods).Select(static (pair, _) => pair.Left.AddRange(pair.Right));

            var properties = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) => BuildProperties.Read(provider.GlobalOptions));

            var compilationAndProperties = context.CompilationProvider.Combine(properties);

            // The compilation changes on every edit, so each check reduces it to a string first: the diagnostics are reported
            // again only when that string changes.
            var mtpV1References = compilationAndProperties.Select(static (input, _) => FindMtpV1References(input.Left, input.Right));
            context.RegisterSourceOutput(mtpV1References, static (spc, references) =>
            {
                foreach (var reference in references.Split(['\n'], StringSplitOptions.RemoveEmptyEntries))
                {
                    spc.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.MtpV1NotSupported, Location.None, reference));
                }
            });

            var invalidStartupObject = compilationAndProperties.Select(static (input, _) => (input.Right.OriginalStartupObject, Problem: FindStartupObjectProblem(input.Left, input.Right)));
            context.RegisterSourceOutput(invalidStartupObject, static (spc, input) =>
            {
                if (input.Problem is not null)
                {
                    spc.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.OriginalStartupObjectInvalid, Location.None, input.OriginalStartupObject, input.Problem));
                }
            });

            var forwardToOriginalMain = compilationAndProperties.Select(static (input, _) =>
                input.Right.IsTestingPlatform || !input.Right.EntryPointEnabled ? null : BuildForwardToOriginalMain(input.Left, input.Right.OriginalStartupObject));

            // Malformed filters are reported as BREAK3000 (by BreakdancePublicApiGenerator, or by BreakdancePublicApiAttributeAnalyzer
            // for attributes) and get no writer.
            var publicApiReferences = BreakdancePublicApiGenerator.CreateReferencesProvider(context)
                .Select(static (references, _) => BreakdancePublicApiGenerator.SelectDistinctValid(references));

            var frameworks = context.MetadataReferencesProvider.Collect().Select(static (references, _) =>
                TestFrameworkDetection.Detect(CSharpCompilation.Create(assemblyName: null, references: references)));

            var rootNamespace = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) => BuildProperties.GetRootNamespace(provider.GlobalOptions));

            context.RegisterSourceOutput(methods.Combine(properties).Combine(forwardToOriginalMain).Combine(publicApiReferences).Combine(frameworks).Combine(rootNamespace), static (spc, input) =>
            {
                var (((((generators, buildProperties), forward), references), detection), ns) = input;

                // The build integration references the hook (MTP) and the entry point (VSTest takeover), so each has to exist
                // exactly when it is referenced.
                if (!buildProperties.IsTestingPlatform && !buildProperties.EntryPointEnabled)
                {
                    return;
                }

                var writerNamespace = PublicApiWriterNamespace(ns, detection.Framework);
                var calls = AddPublicApiWriterCalls(generators, references, writerNamespace, detection);
                spc.AddSource(BaselinesHintName, BuildSource(calls, buildProperties, forward, detection.IsSingleFramework));
                if (!references.IsDefaultOrEmpty)
                {
                    spc.AddSource(PublicApiWritersHintName, BuildPublicApiWriterSource(references, writerNamespace));
                }

                if (!detection.IsSingleFramework)
                {
                    return;
                }

                var attributes = BuildAttributeSource(detection);
                if (attributes is not null)
                {
                    spc.AddSource(AttributesHintName, attributes);
                }

                var baselineTest = BuildBaselineTestAttributeSource(detection);
                if (baselineTest is not null)
                {
                    spc.AddSource(BaselineTestHintName, baselineTest);
                }

                spc.AddSource(WrappersHintName, BuildWrapperSource(calls, buildProperties, detection));
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Builds the statements that forward to the entry point the project would have had without Breakdance, or
        /// <see langword="null"/> when there is none to call.
        /// </summary>
        /// <param name="compilation">The compilation being generated for.</param>
        /// <param name="startupObject">The project's own StartupObject, captured before the takeover, or an empty string.</param>
        /// <returns>
        /// The C# statements that end the generated Main, or <see langword="null"/>.
        /// </returns>
        /// <remarks>
        /// The project's own StartupObject decides which type's Main runs, as the compiler would have. Without one, the single
        /// Main in the compilation is used; more than one would have been CS0017, so none is chosen. Top-level statements
        /// compile to <c>Program.&lt;Main&gt;$</c>. A Main the generated code can see is called directly. A private one (C#'s
        /// default), one in a private nested type, or <c>&lt;Main&gt;$</c> is invoked through reflection, and the original exception
        /// is rethrown unwrapped. A type the generated code cannot name is found through the assembly by its metadata name.
        /// </remarks>
        private static string? BuildForwardToOriginalMain(Compilation compilation, string startupObject)
        {
            List<IMethodSymbol> candidates;
            if (!string.IsNullOrWhiteSpace(startupObject))
            {
                // Only the project's own code, as the compiler requires (CS1555); BREAK2001 reports a type found nowhere else.
                var type = compilation.Assembly.GetTypeByMetadataName(startupObject);
                candidates = type is null ? [] : type.GetMembers().OfType<IMethodSymbol>().Where(IsEntryPointShape).ToList();
            }
            else
            {
                var topLevel = compilation.GetTypeByMetadataName(TopLevelProgramTypeName)?.GetMembers(TopLevelMainMethodName).OfType<IMethodSymbol>() ?? [];
                candidates = compilation.GetSymbolsWithName(MainMethodName, SymbolFilter.Member)
                    .OfType<IMethodSymbol>()
                    .Concat(topLevel)
                    .Where(method => IsEntryPointShape(method) && method.ContainingType.ToDisplayString() is not EntryPointTypeName and not TestSdkProgramTypeName)
                    .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default)
                    .ToList();
            }

            if (candidates.Count != 1)
            {
                return null;
            }

            var main = candidates[0];
            var typeName = main.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var hasArgs = main.Parameters.Length == 1;

            // A Main in a private nested type cannot be named from the generated code, so its type is found by its metadata name.
            var typeExpression = compilation.IsSymbolAccessibleWithin(main.ContainingType, compilation.Assembly)
                ? $"typeof({typeName})"
                : $"typeof(global::{EntryPointTypeName}).Assembly.GetType({Literal(GetMetadataName(main.ContainingType))}, true)";

            // The return types C# allows for Main besides void: int, Task, and Task<int>.
            var returnType = main.ReturnType;
            var returnsInt = returnType.SpecialType == SpecialType.System_Int32;
            var returnsTask = IsTaskType(returnType, TaskTypeName) && returnType is INamedTypeSymbol { Arity: 0 };
            var returnsTaskOfInt = IsTaskType(returnType, TaskTypeName) && returnType is INamedTypeSymbol { Arity: 1 } task && task.TypeArguments[0].SpecialType == SpecialType.System_Int32;

            string? result;
            var prefix = string.Empty;
            if (compilation.IsSymbolAccessibleWithin(main, compilation.Assembly) && main.CanBeReferencedByName)
            {
                result = $"{typeName}.{main.Name}({(hasArgs ? "args" : string.Empty)})";
            }
            else
            {
                prefix =
                    $"var original = {typeExpression}.GetMethod({Literal(main.Name)}, global::System.Reflection.BindingFlags.Static | global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.NonPublic, null, {(hasArgs ? "new[] { typeof(string[]) }" : "global::System.Type.EmptyTypes")}, null);\n" +
                    "            object result;\n" +
                    $"            try {{ result = original.Invoke(null, {(hasArgs ? "new object[] { args }" : "null")}); }}\n" +
                    "            catch (global::System.Reflection.TargetInvocationException ex) when (ex.InnerException is not null) { global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw(); throw; }\n" +
                    "            ";
                result = returnsInt || returnsTask || returnsTaskOfInt ? $"(({returnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})result)" : null;
            }

            return prefix + (returnsTaskOfInt ? $"return await {result};"
                : returnsTask ? $"await {result}; return 0;"
                : returnsInt ? $"return {result};"
                : result is null ? "return 0;"
                : $"{result}; return 0;");
        }

        /// <summary>
        /// Builds the generated source for one target framework.
        /// </summary>
        /// <param name="generators">The baseline generator calls found in the compilation, including the Public API writer.</param>
        /// <param name="properties">The MSBuild properties the build integration exposed to the compiler.</param>
        /// <param name="forwardToOriginalMain">The statements that end the VSTest Main, or <see langword="null"/> to return 0.</param>
        /// <param name="runWrappers"><see langword="true"/> if generated wrapper tests will invoke the generators.</param>
        /// <returns>
        /// The C# source.
        /// </returns>
        private static string BuildSource(ImmutableArray<GeneratorCall> generators, BuildProperties properties, string? forwardToOriginalMain, bool runWrappers)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable disable");
            sb.AppendLine($"namespace {BreakdanceNames.AssembliesNamespace}");
            sb.AppendLine("{");

            if (properties.IsTestingPlatform)
            {
                // Microsoft.Testing.Platform's generated SelfRegisteredExtensions calls this hook, and a hand-written Main can (BREAK2100).
                sb.AppendLine("    /// <summary>Registers Breakdance with Microsoft.Testing.Platform.</summary>");
                sb.AppendLine($"    public static class {BreakdanceNames.MtpHookClassName}");
                sb.AppendLine("    {");
                sb.AppendLine("        /// <summary>Adds the Breakdance extension, which handles --breakdance-generate, to the test application. A Main that does not call AddSelfRegisteredExtensions calls this.</summary>");
                sb.AppendLine($"        public static void {BreakdanceNames.MtpHookMethodName}(global::Microsoft.Testing.Platform.Builder.ITestApplicationBuilder builder, string[] args)");
                sb.AppendLine($"            => global::Microsoft.Testing.Platform.Builder.BreakdanceTestingPlatformExtensions.AddBreakdance(builder, {BaselinesClassName}.{GenerateBaselinesMethodName}, {(runWrappers ? "true" : "false")});");
                sb.AppendLine("    }");
            }
            else
            {
                // This Main is the StartupObject. VSTest never calls Main, so it only runs when the assembly is started directly.
                sb.AppendLine($"    internal static class {EntryPointClassName}");
                sb.AppendLine("    {");
                sb.AppendLine($"        internal static async global::System.Threading.Tasks.Task<int> {MainMethodName}(string[] args)");
                sb.AppendLine("        {");
                sb.AppendLine($"            if (global::System.Array.IndexOf(args, {Literal(GenerateArgument)}) >= 0)");
                sb.AppendLine("            {");
                sb.AppendLine($"                return await {BaselinesClassName}.{GenerateBaselinesMethodName}();");
                sb.AppendLine("            }");
                sb.AppendLine();
                sb.AppendLine($"            {forwardToOriginalMain ?? "return 0;"}");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
            }

            sb.AppendLine();
            sb.AppendLine($"    internal static class {BaselinesClassName}");
            sb.AppendLine("    {");
            sb.AppendLine($"        internal const string TargetFramework = {Literal(properties.TargetFramework)};");
            sb.AppendLine($"        internal const string DefaultTargetFramework = {Literal(properties.DefaultTargetFramework)};");
            sb.AppendLine();
            sb.AppendLine($"        static {BaselinesClassName}()");
            sb.AppendLine("        {");
            sb.AppendLine($"            {BreakdanceNames.GenerateTypeName}.TargetFramework = TargetFramework;");
            sb.AppendLine($"            {BreakdanceNames.GenerateTypeName}.Application = $\"{{typeof({BaselinesClassName}).Assembly.GetName().Name}} ({{TargetFramework}})\";");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine($"        internal static async global::System.Threading.Tasks.Task<int> {GenerateBaselinesMethodName}()");
            sb.AppendLine("        {");
            sb.AppendLine("            var failures = 0;");
            sb.AppendLine("            global::System.Console.WriteLine($\"[Breakdance] Generating baselines for {TargetFramework} on {(global::System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription)}\");");

            var isDefaultTargetFramework = string.Equals(properties.TargetFramework, properties.DefaultTargetFramework, StringComparison.OrdinalIgnoreCase);

            foreach (var call in generators)
            {
                // Methods that are not per-TFM are compiled in only for the default target framework.
                if (!call.PerTfm && !isDefaultTargetFramework)
                {
                    sb.AppendLine($"            global::System.Console.WriteLine({Literal($"[Breakdance] SKIP {call.Name} (runs on {properties.DefaultTargetFramework})")});");
                    continue;
                }

                sb.AppendLine("            try");
                sb.AppendLine("            {");
                sb.AppendLine($"                {call.Invocation};");
                sb.AppendLine($"                global::System.Console.WriteLine({Literal($"[Breakdance] OK   {call.Name}")});");
                sb.AppendLine("            }");
                sb.AppendLine("            catch (global::System.Exception ex)");
                sb.AppendLine("            {");
                sb.AppendLine("                failures++;");
                sb.AppendLine($"                global::System.Console.Error.WriteLine({Literal($"[Breakdance] FAIL {call.Name}: ")} + ex);");
                sb.AppendLine("            }");
            }

            sb.AppendLine($"            var application = $\"{{typeof({BaselinesClassName}).Assembly.GetName().Name}} ({{TargetFramework}})\";");
            sb.AppendLine("            global::System.Console.WriteLine(failures == 0 ? $\"[Breakdance] Baseline generation succeeded for {application}.\" : $\"[Breakdance] Baseline generation FAILED for {application}.\");");
            sb.AppendLine("            return failures == 0 ? 0 : 1;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            return sb.ToString();
        }

        /// <summary>
        /// Describes how to call one baseline generator method, or returns <see langword="null"/> when its parameters are not
        /// ones Breakdance can supply.
        /// </summary>
        /// <param name="method">The method marked with the generator attribute.</param>
        /// <param name="perTfm">Whether the method runs for every target framework, or only the default one.</param>
        /// <returns>
        /// The display name and the C# expression that calls the method.
        /// </returns>
        /// <remarks>
        /// Arguments are matched by name; see <see cref="BaselineMethodParameters"/>.
        /// </remarks>
        private static GeneratorCall? DescribeGenerator(IMethodSymbol method, bool perTfm)
        {
            // BreakdanceBaselineAnalyzer reports the methods the generated code cannot call (BREAK1000, BREAK1100, BREAK1101).
            if (!BaselineMethodParameters.TryGetArguments(method, out var arguments, out _) || !CanCall(method, out _, out _))
            {
                return null;
            }

            var containingType = method.ContainingType;
            var type = containingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var target = method.IsStatic ? type : $"new {type}()";
            var invocation = $"{target}.{method.Name}({arguments})";
            var isAsync = IsTaskType(method.ReturnType);
            if (isAsync)
            {
                invocation = "await " + invocation;
            }

            var qualifiedArguments = arguments
                .Replace(BaselineMethodParameters.TargetFrameworkArgument, TargetFrameworkExpression());

            return new GeneratorCall(
                $"{containingType.Name}.{method.Name}",
                invocation,
                perTfm,
                containingType.ContainingNamespace is { IsGlobalNamespace: false } ns ? ns.ToDisplayString() : string.Empty,
                containingType.Name,
                type,
                method.Name,
                qualifiedArguments,
                method.IsStatic,
                isAsync,
                containingType.ContainingType is null && IsPartialDeclaration(containingType),
                containingType.IsStatic,
                HasTestClass(containingType),
                TypeKeyword(containingType),
                AccessibilityKeyword(containingType));
        }

        /// <summary>
        /// Adds a registry call for the Public API writer so the wrapper and the registry share one list.
        /// </summary>
        /// <param name="generators">The baseline generator calls found in the compilation.</param>
        /// <param name="publicApiReferences">The referenced assemblies marked with <c>BreakdancePublicApi</c>.</param>
        /// <param name="writerNamespace">The namespace of <see cref="BreakdanceNames.PublicApiBaselinesClassName"/>.</param>
        /// <param name="detection">The detected framework, so wrappers can skip a second <c>[TestClass]</c>.</param>
        /// <returns>
        /// <paramref name="generators"/> plus the writer call when any reference is marked.
        /// </returns>
        private static ImmutableArray<GeneratorCall> AddPublicApiWriterCalls(ImmutableArray<GeneratorCall> generators, ImmutableArray<PublicApiReference> publicApiReferences, string writerNamespace, TestFrameworkDetection detection)
        {
            if (publicApiReferences.IsDefaultOrEmpty)
            {
                return generators;
            }

            var typeName = BreakdanceNames.PublicApiBaselinesClassName;
            var type = string.IsNullOrWhiteSpace(writerNamespace) ? $"global::{typeName}" : $"global::{writerNamespace}.{typeName}";
            return generators.Add(new GeneratorCall(
                $"{typeName}.{PublicApiWriterMethodName}",
                $"{type}.{PublicApiWriterMethodName}({BaselineMethodParameters.ProjectPathArgument}, TargetFramework)",
                PerTfm: true,
                writerNamespace,
                typeName,
                type,
                PublicApiWriterMethodName,
                $"{BaselineMethodParameters.ProjectPathArgument}, global::{BreakdanceNames.AssembliesNamespace}.{BaselinesClassName}.{BaselineMethodParameters.TargetFrameworkArgument}",
                IsStatic: true,
                IsAsync: false,
                IsPartial: true,
                IsStaticType: false,
                HasTestClass: detection.Framework is TestFramework.MSTest or TestFramework.NUnit,
                "class",
                "public"));
        }

        /// <summary>
        /// Builds the Public API baseline writer on <see cref="BreakdanceNames.PublicApiBaselinesClassName"/>.
        /// </summary>
        /// <param name="references">The marked references, one per assembly.</param>
        /// <param name="writerNamespace">The class's namespace, or empty for the global namespace.</param>
        /// <returns>
        /// The C# source.
        /// </returns>
        /// <remarks>
        /// The wrapper on the same partial type is <c>__BreakdanceGenerate_</c> plus <see cref="PublicApiWriterMethodName"/>.
        /// A generator sees neither another generator's output nor its own, so the method is also registered through
        /// <see cref="AddPublicApiWriterCalls"/>; the attribute is kept for tools that discover baseline methods by reflection.
        /// </remarks>
        private static string BuildPublicApiWriterSource(ImmutableArray<PublicApiReference> references, string writerNamespace)
        {
            var namespaced = !string.IsNullOrWhiteSpace(writerNamespace);
            var indent = namespaced ? "    " : string.Empty;
            var member = indent + "    ";
            var body = member + "    ";

            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable disable");
            if (namespaced)
            {
                sb.AppendLine($"namespace {writerNamespace}");
                sb.AppendLine("{");
            }

            sb.AppendLine($"{indent}/// <summary>Writes the Public API baseline of each referenced assembly marked with BreakdancePublicApi.</summary>");
            sb.AppendLine($"{indent}public partial class {BreakdanceNames.PublicApiBaselinesClassName}");
            sb.AppendLine($"{indent}{{");
            sb.AppendLine($"{member}/// <summary>Writes the Public API baseline of each marked assembly for the target framework being built.</summary>");
            sb.AppendLine($"{member}[global::{BreakdanceNames.AssembliesNamespace}.{BaselineAttributeShortName}({PerTfmPropertyName} = true)]");
            sb.AppendLine($"{member}public static void {PublicApiWriterMethodName}(string projectPath, string {BaselineMethodParameters.TfmParameterName})");
            sb.AppendLine($"{member}{{");
            foreach (var reference in references)
            {
                sb.AppendLine($"{body}{BreakdanceNames.PublicApiBaselineHelpersTypeName}.WriteReport(projectPath, {BaselineMethodParameters.TfmParameterName}, {Literal(reference.AssemblyFileName)}, {BreakdanceNames.PublicApiReportsTypeName}.{GetIdentifier(reference.AssemblyFileName)});");
            }

            sb.AppendLine($"{member}}}");
            sb.AppendLine($"{indent}}}");
            if (namespaced)
            {
                sb.AppendLine("}");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Writes the C# accessibility of a type the generated partial or peer must match.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// <c>public</c> or <c>internal</c>.
        /// </returns>
        private static string AccessibilityKeyword(INamedTypeSymbol type) => type.DeclaredAccessibility == Accessibility.Public ? "public" : "internal";

        /// <summary>
        /// The generated expression that reads this compilation's target framework from <c>BreakdanceBaselines</c>.
        /// </summary>
        /// <returns>
        /// A <c>global::</c> member access.
        /// </returns>
        private static string TargetFrameworkExpression() =>
            $"global::{BreakdanceNames.AssembliesNamespace}.{BaselinesClassName}.{BaselineMethodParameters.TargetFrameworkArgument}";

        /// <summary>
        /// Builds the <c>GetArguments</c> helper that injects this compilation's target framework into a <c>tfm</c> parameter.
        /// </summary>
        /// <returns>
        /// The C# source of the helper method.
        /// </returns>
        private static string BuildGetArgumentsHelper()
        {
            var tfm = TargetFrameworkExpression();
            return $$"""
                            private static object[] GetArguments(global::System.Reflection.MethodInfo method)
                            {
                                var parameters = method.GetParameters();
                                if (parameters.Length == 0)
                                {
                                    return global::System.Array.Empty<object>();
                                }

                                if (parameters.Length == 1
                                    && parameters[0].ParameterType == typeof(string)
                                    && string.Equals(parameters[0].Name, "{{BaselineMethodParameters.TfmParameterName}}", global::System.StringComparison.OrdinalIgnoreCase))
                                {
                                    return new object[] { {{tfm}} };
                                }

                                return global::System.Array.Empty<object>();
                            }
                """;
        }

        /// <summary>
        /// Wraps a generated type in the <c>Breakdance.Assemblies</c> namespace.
        /// </summary>
        /// <param name="typeBody">The type declaration, indented for a namespace body.</param>
        /// <returns>
        /// The C# source file.
        /// </returns>
        private static string GeneratedAssembliesSource(string typeBody) => $$"""
            // <auto-generated/>
            #nullable disable
            namespace {{BreakdanceNames.AssembliesNamespace}}
            {
            {{typeBody}}
            }
            """;

        /// <summary>
        /// Builds the generated skip/condition attribute for the project's one test framework, or <see langword="null"/> when
        /// that framework has no type to derive from.
        /// </summary>
        /// <param name="detection">The detected framework and skip/condition types.</param>
        /// <returns>
        /// The C# source, or <see langword="null"/>.
        /// </returns>
        private static string? BuildAttributeSource(TestFrameworkDetection detection)
        {
            var generate = BreakdanceNames.GenerateTypeName;
            if (detection.Framework == TestFramework.MSTest && detection.HasConditionBase)
            {
                return GeneratedAssembliesSource($$"""
                        [global::System.AttributeUsageAttribute(global::System.AttributeTargets.Method | global::System.AttributeTargets.Class)]
                        internal sealed class BreakdanceGenerateConditionAttribute : global::Microsoft.VisualStudio.TestTools.UnitTesting.ConditionBaseAttribute
                        {
                            public BreakdanceGenerateConditionAttribute()
                                : base(global::Microsoft.VisualStudio.TestTools.UnitTesting.ConditionMode.Include)
                            {
                            }

                            public override string GroupName => {{generate}}.Category;

                            public override bool IsConditionMet => {{generate}}.IsRequested;
                        }
                    """);
            }

            if (detection.Framework == TestFramework.NUnit && detection.HasNUnitApplyToTest)
            {
                return GeneratedAssembliesSource($$"""
                        [global::System.AttributeUsageAttribute(global::System.AttributeTargets.Method | global::System.AttributeTargets.Class)]
                        internal sealed class BreakdanceGenerateConditionAttribute : global::NUnit.Framework.NUnitAttribute, global::NUnit.Framework.Interfaces.IApplyToTest
                        {
                            public void ApplyToTest(global::NUnit.Framework.Internal.Test test)
                            {
                                if (test.RunState == global::NUnit.Framework.Interfaces.RunState.NotRunnable || {{generate}}.IsRequested)
                                {
                                    return;
                                }

                                test.RunState = global::NUnit.Framework.Interfaces.RunState.Ignored;
                                test.Properties.Set(global::NUnit.Framework.Internal.PropertyNames.SkipReason, {{generate}}.SkipReason);
                            }
                        }
                    """);
            }

            if (detection.Framework == TestFramework.TUnit && detection.HasTUnitSkip)
            {
                return GeneratedAssembliesSource($$"""
                        internal sealed class BreakdanceGenerateSkipAttribute : global::TUnit.Core.SkipAttribute
                        {
                            public BreakdanceGenerateSkipAttribute()
                                : base({{generate}}.SkipReason)
                            {
                            }

                            public override global::System.Threading.Tasks.Task<bool> ShouldSkip(global::TUnit.Core.TestRegisteredContext context) =>
                                global::System.Threading.Tasks.Task.FromResult(!{{generate}}.IsRequested);
                        }
                    """);
            }

            return null;
        }

        /// <summary>
        /// Builds the generated <c>[BreakdanceBaselineTest]</c> attribute for MSTest, NUnit, or xUnit, or
        /// <see langword="null"/> when TUnit already emitted it as post-initialization output, or no framework is referenced.
        /// </summary>
        /// <param name="detection">The detected framework and data-source types.</param>
        /// <returns>
        /// The C# source, or <see langword="null"/>.
        /// </returns>
        private static string? BuildBaselineTestAttributeSource(TestFrameworkDetection detection)
        {
            var argumentsHelper = BuildGetArgumentsHelper();

            if (detection.Framework == TestFramework.MSTest && detection.HasMSTestDataSource)
            {
                var unfolding = detection.HasMSTestUnfoldingStrategy
                    ? $$"""

                            public {{BaselineTestAttributeClassName}}()
                            {
                                UnfoldingStrategy = global::Microsoft.VisualStudio.TestTools.UnitTesting.TestDataSourceUnfoldingStrategy.Fold;
                            }
                    """
                    : string.Empty;
                return GeneratedAssembliesSource($$"""
                        [global::System.AttributeUsageAttribute(global::System.AttributeTargets.Method, AllowMultiple = false)]
                        internal sealed class {{BaselineTestAttributeClassName}} : global::Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute, global::Microsoft.VisualStudio.TestTools.UnitTesting.ITestDataSource
                        {{{unfolding}}
                            public global::System.Collections.Generic.IEnumerable<object[]> GetData(global::System.Reflection.MethodInfo methodInfo)
                            {
                                yield return GetArguments(methodInfo);
                            }

                            public string GetDisplayName(global::System.Reflection.MethodInfo methodInfo, object[] data) => methodInfo.Name;

                    {{argumentsHelper}}
                        }
                    """);
            }

            if (detection.Framework == TestFramework.NUnit)
            {
                return GeneratedAssembliesSource($$"""
                        [global::System.AttributeUsageAttribute(global::System.AttributeTargets.Method, AllowMultiple = false)]
                        internal sealed class {{BaselineTestAttributeClassName}} : global::NUnit.Framework.NUnitAttribute, global::NUnit.Framework.Interfaces.ITestBuilder, global::NUnit.Framework.Interfaces.IImplyFixture
                        {
                            public global::System.Collections.Generic.IEnumerable<global::NUnit.Framework.Internal.TestMethod> BuildFrom(global::NUnit.Framework.Interfaces.IMethodInfo method, global::NUnit.Framework.Internal.Test suite)
                            {
                                var builder = new global::NUnit.Framework.Internal.Builders.NUnitTestCaseBuilder();
                                var parameters = new global::NUnit.Framework.Internal.TestCaseParameters(GetArguments(method.MethodInfo));
                                yield return builder.BuildTestMethod(method, suite, parameters);
                            }

                    {{argumentsHelper}}
                        }
                    """);
            }

            if (detection.Framework == TestFramework.XUnit && detection.HasXUnitDataAttribute)
            {
                return GeneratedAssembliesSource($$"""
                        [global::System.AttributeUsageAttribute(global::System.AttributeTargets.Method, AllowMultiple = false)]
                        internal sealed class {{BaselineTestAttributeClassName}} : global::Xunit.TheoryAttribute, global::Xunit.v3.IDataAttribute
                        {
                            public {{BaselineTestAttributeClassName}}(
                                [global::System.Runtime.CompilerServices.CallerFilePath] string sourceFilePath = "",
                                [global::System.Runtime.CompilerServices.CallerLineNumber] int sourceLineNumber = 0)
                                : base(sourceFilePath, sourceLineNumber)
                            {
                            }

                            bool? global::Xunit.v3.IDataAttribute.Explicit => null;
                            string global::Xunit.v3.IDataAttribute.Label => null;
                            string global::Xunit.v3.IDataAttribute.Skip => null;
                            global::System.Type global::Xunit.v3.IDataAttribute.SkipType => null;
                            string global::Xunit.v3.IDataAttribute.SkipUnless => null;
                            string global::Xunit.v3.IDataAttribute.SkipWhen => null;
                            string global::Xunit.v3.IDataAttribute.TestDisplayName => null;
                            int? global::Xunit.v3.IDataAttribute.Timeout => null;
                            string[] global::Xunit.v3.IDataAttribute.Traits => null;

                            public global::System.Threading.Tasks.ValueTask<global::System.Collections.Generic.IReadOnlyCollection<global::Xunit.ITheoryDataRow>> GetData(
                                global::System.Reflection.MethodInfo testMethod,
                                global::Xunit.Sdk.DisposalTracker disposalTracker)
                            {
                                global::System.Collections.Generic.IReadOnlyCollection<global::Xunit.ITheoryDataRow> rows =
                                    new global::Xunit.ITheoryDataRow[] { new global::Xunit.TheoryDataRow(GetArguments(testMethod)) };
                                return new global::System.Threading.Tasks.ValueTask<global::System.Collections.Generic.IReadOnlyCollection<global::Xunit.ITheoryDataRow>>(rows);
                            }

                            public bool SupportsDiscoveryEnumeration() => true;

                    {{argumentsHelper}}
                        }
                    """);
            }

            if (detection.Framework == TestFramework.XUnit)
            {
                return GeneratedAssembliesSource($$"""
                        [global::System.AttributeUsageAttribute(global::System.AttributeTargets.Method, AllowMultiple = false)]
                        internal sealed class {{BaselineTestAttributeClassName}} : global::Xunit.TheoryAttribute
                        {
                            public {{BaselineTestAttributeClassName}}()
                            {
                            }
                        }
                    """);
            }

            return null;
        }

        /// <summary>
        /// Builds the TUnit <c>[BreakdanceBaselineTest]</c> attribute as post-initialization output, compiled only when
        /// <c>BREAKDANCE_TUNIT</c> is defined.
        /// </summary>
        /// <returns>
        /// The C# source.
        /// </returns>
        private static string BuildTUnitBaselineTestAttributeSource()
        {
            var ns = BreakdanceNames.AssembliesNamespace;
            var tfm = TargetFrameworkExpression();
            return $$"""
                // <auto-generated/>
                #nullable disable
                #if {{TUnitSymbol}}
                namespace {{ns}}
                {
                    [global::System.AttributeUsageAttribute(global::System.AttributeTargets.Method, AllowMultiple = false)]
                    internal sealed class {{BaselineTestAttributeClassName}} : global::System.Attribute, global::TUnit.Core.IDataSourceAttribute
                    {
                        public bool SkipIfEmpty { get; set; }

                        public bool DeferEnumeration { get; set; }

                        public async global::System.Collections.Generic.IAsyncEnumerable<global::System.Func<global::System.Threading.Tasks.Task<object[]>>> GetDataRowsAsync(global::TUnit.Core.DataGeneratorMetadata dataGeneratorMetadata)
                        {
                            var arguments = GetArguments(dataGeneratorMetadata.TestInformation?.Parameters);
                            yield return () => global::System.Threading.Tasks.Task.FromResult(arguments);
                            await global::System.Threading.Tasks.Task.CompletedTask;
                        }

                        private static object[] GetArguments(global::TUnit.Core.ParameterMetadata[] parameters)
                        {
                            if (parameters is null || parameters.Length == 0)
                            {
                                return global::System.Array.Empty<object>();
                            }

                            if (parameters.Length == 1
                                && parameters[0].Type == typeof(string)
                                && string.Equals(parameters[0].Name, "{{BaselineMethodParameters.TfmParameterName}}", global::System.StringComparison.OrdinalIgnoreCase))
                            {
                                return new object[] { {{tfm}} };
                            }

                            return global::System.Array.Empty<object>();
                        }
                    }
                }
                #endif
                """;
        }

        /// <summary>
        /// Writes the test-framework attributes stamped on every wrapper method.
        /// </summary>
        /// <param name="sb">The source being built.</param>
        /// <param name="detection">The detected framework and skip/condition types.</param>
        /// <param name="indent">The spaces before each attribute.</param>
        private static void BuildWrapperAttributes(StringBuilder sb, TestFrameworkDetection detection, string indent)
        {
            var category = $"{BreakdanceNames.GenerateTypeName}.Category";
            switch (detection.Framework)
            {
                case TestFramework.MSTest:
                    sb.AppendLine($"{indent}[global::Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]");
                    sb.AppendLine($"{indent}[global::Microsoft.VisualStudio.TestTools.UnitTesting.TestCategory({category})]");
                    if (detection.HasConditionBase)
                    {
                        sb.AppendLine($"{indent}[global::{BreakdanceNames.AssembliesNamespace}.BreakdanceGenerateCondition]");
                    }

                    break;
                case TestFramework.NUnit:
                    sb.AppendLine($"{indent}[global::NUnit.Framework.Test]");
                    sb.AppendLine($"{indent}[global::NUnit.Framework.Category({category})]");
                    if (detection.HasNUnitApplyToTest)
                    {
                        sb.AppendLine($"{indent}[global::{BreakdanceNames.AssembliesNamespace}.BreakdanceGenerateCondition]");
                    }

                    break;
                case TestFramework.TUnit:
                    sb.AppendLine($"{indent}[global::TUnit.Core.Test]");
                    sb.AppendLine($"{indent}[global::TUnit.Core.Category({category})]");
                    if (detection.HasTUnitSkip)
                    {
                        sb.AppendLine($"{indent}[global::{BreakdanceNames.AssembliesNamespace}.BreakdanceGenerateSkip]");
                    }

                    break;
                default:
                    if (detection.HasXUnitSkipUnless)
                    {
                        sb.AppendLine($"{indent}[global::Xunit.Fact(Skip = {BreakdanceNames.GenerateTypeName}.SkipReason, SkipUnless = \"IsRequested\", SkipType = typeof({BreakdanceNames.GenerateTypeName}))]");
                    }
                    else
                    {
                        sb.AppendLine($"{indent}[global::Xunit.Fact]");
                    }

                    sb.AppendLine($"{indent}[global::Xunit.Trait(\"Category\", {category})]");
                    break;
            }
        }

        /// <summary>
        /// Writes one wrapper test method that calls a baseline generator through <c>BreakdanceGenerate.Run</c>.
        /// </summary>
        /// <param name="sb">The source being built.</param>
        /// <param name="call">The baseline generator.</param>
        /// <param name="detection">The detected framework and skip/condition types.</param>
        /// <param name="callExpression">The C# expression that calls the user method, without <c>await</c>.</param>
        private static void BuildWrapperMethod(StringBuilder sb, GeneratorCall call, TestFrameworkDetection detection, string callExpression)
        {
            var generate = BreakdanceNames.GenerateTypeName;
            sb.AppendLine($"        /// <summary>Runs {call.Name} when baseline generation is requested.</summary>");
            BuildWrapperAttributes(sb, detection, "        ");
            if (call.IsAsync)
            {
                sb.AppendLine($"        public global::System.Threading.Tasks.Task {WrapperMethodPrefix}{call.MethodName}() =>");
                sb.AppendLine($"            {generate}.RunAsync({Literal(call.Name)}, async () => await {callExpression});");
            }
            else
            {
                sb.AppendLine($"        public void {WrapperMethodPrefix}{call.MethodName}() =>");
                sb.AppendLine($"            {generate}.Run({Literal(call.Name)}, () => {callExpression});");
            }

            sb.AppendLine();
        }

        /// <summary>
        /// Builds the generated wrapper tests for one target framework.
        /// </summary>
        /// <param name="generators">The baseline generator calls, including Public API writers.</param>
        /// <param name="properties">The MSBuild properties the build integration exposed to the compiler.</param>
        /// <param name="detection">The detected framework and skip/condition types.</param>
        /// <returns>
        /// The C# source.
        /// </returns>
        private static string BuildWrapperSource(ImmutableArray<GeneratorCall> generators, BuildProperties properties, TestFrameworkDetection detection)
        {
            var isDefaultTargetFramework = string.Equals(properties.TargetFramework, properties.DefaultTargetFramework, StringComparison.OrdinalIgnoreCase);
            var calls = generators.Where(call => call.PerTfm || isDefaultTargetFramework).ToList();
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable disable");

            foreach (var group in calls.GroupBy(call => (call.ContainingNamespace, call.ContainingTypeName)))
            {
                var sample = group.First();
                var ns = sample.ContainingNamespace;
                var typeName = sample.ContainingTypeName;
                // Same type so ClassInitialize and TestInitialize run. Never a subclass: inherited [TestMethod]/[Fact]/[Test]
                // methods would be discovered twice. Static types cannot hold instance wrappers, so they get a peer.
                var sameType = sample.IsPartial && !sample.IsStaticType;
                var namespaced = !string.IsNullOrWhiteSpace(ns);
                if (namespaced)
                {
                    sb.AppendLine($"namespace {ns}");
                    sb.AppendLine("{");
                }

                var indent = namespaced ? "    " : "";
                if (!sameType || !sample.HasTestClass)
                {
                    if (detection.Framework == TestFramework.MSTest)
                    {
                        sb.AppendLine($"{indent}[global::Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]");
                    }
                    else if (detection.Framework == TestFramework.NUnit)
                    {
                        sb.AppendLine($"{indent}[global::NUnit.Framework.TestFixture]");
                    }
                }

                sb.AppendLine(sameType
                    ? $"{indent}{sample.Accessibility} partial {sample.TypeKeyword} {typeName}"
                    : $"{indent}{sample.Accessibility} class {typeName}{WrapperTypeSuffix}");

                sb.AppendLine($"{indent}{{");
                foreach (var call in group)
                {
                    var expression = sameType
                        ? $"{call.MethodName}({call.QualifiedArguments})"
                        : call.IsStatic
                            ? $"{call.FullyQualifiedType}.{call.MethodName}({call.QualifiedArguments})"
                            : $"new {call.FullyQualifiedType}().{call.MethodName}({call.QualifiedArguments})";
                    BuildWrapperMethod(sb, call, detection, expression);
                }

                sb.AppendLine($"{indent}}}");
                if (namespaced)
                {
                    sb.AppendLine("}");
                }

                sb.AppendLine();
            }

            return sb.ToString();
        }

        /// <summary>
        /// Determines whether a type already has MSTest's <c>[TestClass]</c> or NUnit's <c>[TestFixture]</c>.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// <see langword="true"/> if the attribute is present; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasTestClass(INamedTypeSymbol type)
        {
            foreach (var attribute in type.GetAttributes())
            {
                if (attribute.AttributeClass?.Name is "TestClassAttribute" or "TestFixtureAttribute")
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Determines whether any declaration of <paramref name="type"/> has the <c>partial</c> modifier.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// <see langword="true"/> if a declaration is <c>partial</c>; otherwise, <see langword="false"/>.
        /// </returns>
        internal static bool IsPartialDeclaration(INamedTypeSymbol type) =>
            type.DeclaringSyntaxReferences.Any(reference =>
                reference.GetSyntax() is TypeDeclarationSyntax declaration &&
                declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)));

        /// <summary>
        /// Writes the C# keyword for a type the generated partial must match.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// <c>class</c>, <c>struct</c>, or <c>record</c>.
        /// </returns>
        private static string TypeKeyword(INamedTypeSymbol type) => type switch
        {
            { IsRecord: true, IsValueType: true } => "record struct",
            { IsRecord: true } => "record",
            { TypeKind: TypeKind.Struct } => "struct",
            _ => "class",
        };

        /// <summary>
        /// Finds the Microsoft.Testing.* assemblies older than 2.0 an MTP project references, for BREAK0100.
        /// </summary>
        /// <param name="compilation">The compilation being generated for.</param>
        /// <param name="properties">The MSBuild properties the build integration exposed to the compiler.</param>
        /// <returns>
        /// Each distinct <c>Name Version</c> on its own line, or an empty string.
        /// </returns>
        /// <remarks>
        /// VSTest projects never run on Microsoft.Testing.Platform, so they are exempt.
        /// </remarks>
        private static string FindMtpV1References(Compilation compilation, BuildProperties properties)
        {
            if (!properties.IsTestingPlatform)
            {
                return string.Empty;
            }

            HashSet<string>? references = null;
            foreach (var assembly in compilation.ReferencedAssemblyNames)
            {
                if (assembly.Version.Major < 2 && assembly.Name.StartsWith(TestingPlatformAssemblyPrefix, StringComparison.Ordinal))
                {
                    (references ??= []).Add($"{assembly.Name} {assembly.Version}");
                }
            }

            return references is null ? string.Empty : string.Join("\n", references);
        }

        /// <summary>
        /// Finds what is wrong with the project's own StartupObject, for BREAK2001.
        /// </summary>
        /// <param name="compilation">The compilation being generated for.</param>
        /// <param name="properties">The MSBuild properties the build integration exposed to the compiler.</param>
        /// <returns>
        /// The end of the message, or <see langword="null"/> when the StartupObject is fine or Breakdance did not replace it.
        /// </returns>
        private static string? FindStartupObjectProblem(Compilation compilation, BuildProperties properties)
        {
            if (!properties.EntryPointEnabled || string.IsNullOrWhiteSpace(properties.OriginalStartupObject))
            {
                return null;
            }

            // The compiler looks only in the project's own code (CS1555), so a type in a referenced assembly is not found either.
            return compilation.Assembly.GetTypeByMetadataName(properties.OriginalStartupObject) switch
            {
                null => "could not be found",
                var type when !type.GetMembers().OfType<IMethodSymbol>().Any(IsEntryPointShape) => "does not contain a suitable static 'Main' method",
                _ => null,
            };
        }

        /// <summary>
        /// Gets the name reflection finds a type by, such as <c>Consumer.Outer+Inner</c> for a nested type.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>
        /// The namespace, the containing types joined with <c>+</c>, and the type's metadata name.
        /// </returns>
        private static string GetMetadataName(INamedTypeSymbol type)
        {
            if (type.ContainingType is { } containingType)
            {
                return GetMetadataName(containingType) + "+" + type.MetadataName;
            }

            return type.ContainingNamespace is { IsGlobalNamespace: false } containingNamespace
                ? containingNamespace.ToDisplayString() + "." + type.MetadataName
                : type.MetadataName;
        }

        /// <summary>
        /// Determines whether a method can be a C# entry point: static, named Main (or <c>&lt;Main&gt;$</c> for top-level statements),
        /// and taking nothing or the argument array.
        /// </summary>
        /// <param name="method">The method to check.</param>
        /// <returns>
        /// <see langword="true"/> if the method has an entry point's shape; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsEntryPointShape(IMethodSymbol method) =>
            method.IsStatic && method.Name is MainMethodName or TopLevelMainMethodName && method.Parameters.Length <= 1;

        /// <summary>
        /// Resolves the namespace of <see cref="BreakdanceNames.PublicApiBaselinesClassName"/> so the writer is the same type as
        /// the verification tests.
        /// </summary>
        /// <param name="rootNamespace">The project's root namespace, or empty for the global namespace.</param>
        /// <param name="framework">The detected test framework.</param>
        /// <returns>
        /// <paramref name="rootNamespace"/>, or empty when the framework is TUnit or the property is empty.
        /// </returns>
        /// <remarks>
        /// TUnit's post-initialization <c>[Test]</c> cannot read <c>RootNamespace</c>, so that class is in the global namespace.
        /// </remarks>
        private static string PublicApiWriterNamespace(string rootNamespace, TestFramework framework) =>
            framework == TestFramework.TUnit || string.IsNullOrWhiteSpace(rootNamespace) ? string.Empty : rootNamespace;

        /// <summary>
        /// Reads <c>PerTfm</c> from a <c>[BreakdanceBaseline]</c> usage.
        /// </summary>
        /// <param name="attributes">The matching attributes on the method (at most one; the attribute disallows repeats).</param>
        /// <returns>
        /// The named argument's value, or <see langword="false"/> when it is not set.
        /// </returns>
        private static bool ReadPerTfm(ImmutableArray<AttributeData> attributes)
        {
            foreach (var attribute in attributes)
            {
                foreach (var argument in attribute.NamedArguments)
                {
                    if (argument.Key == PerTfmPropertyName && argument.Value.Value is true)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        #endregion

    }

}
