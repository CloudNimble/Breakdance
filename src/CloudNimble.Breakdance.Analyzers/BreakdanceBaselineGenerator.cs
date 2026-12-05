using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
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
    ///     Microsoft.Testing.Platform projects get <c>BreakdanceTestingPlatformBuilderHook</c>, which registers the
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
        /// The generated class that holds the Public API baseline writers.
        /// </summary>
        private const string PublicApiWritersTypeName = "BreakdancePublicApiBaselines";

        /// <summary>
        /// The name of <c>System.Threading.Tasks.Task</c> and <c>Task&lt;T&gt;</c>.
        /// </summary>
        private const string TaskTypeName = "Task";

        /// <summary>
        /// The name of the empty Main that Microsoft.NET.Test.Sdk generates; VSTest never calls it, so it is never forwarded to.
        /// </summary>
        private const string TestSdkProgramTypeName = "AutoGeneratedProgram";

        /// <summary>
        /// The name prefix of the Microsoft.Testing.Platform assemblies, which must be 2.0 or later (BREAK0100).
        /// </summary>
        private const string TestingPlatformAssemblyPrefix = "Microsoft.Testing.";

        /// <summary>
        /// The generated class Microsoft.Testing.Platform calls to register Breakdance; <c>Breakdance.Assemblies.targets</c>
        /// names it in a <c>TestingPlatformBuilderHook</c> item.
        /// </summary>
        private const string TestingPlatformHookClassName = "BreakdanceTestingPlatformBuilderHook";

        /// <summary>
        /// The name the compiler gives the Main it generates for top-level statements.
        /// </summary>
        private const string TopLevelMainMethodName = "<Main>$";

        /// <summary>
        /// The class the compiler puts the top-level statements' Main in.
        /// </summary>
        private const string TopLevelProgramTypeName = "Program";

        /// <summary>
        /// The name of <c>System.Threading.Tasks.ValueTask</c> and <c>ValueTask&lt;T&gt;</c>.
        /// </summary>
        private const string ValueTaskTypeName = "ValueTask";

        /// <summary>
        /// The prefix of each generated Public API baseline writer method, followed by the assembly's identifier.
        /// </summary>
        private const string WriterMethodPrefix = "Write";

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // Methods whose parameters Breakdance cannot supply are dropped here; BreakdanceBaselineAnalyzer reports them (BREAK1000).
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

            context.RegisterSourceOutput(methods.Combine(properties).Combine(forwardToOriginalMain).Combine(publicApiReferences), static (spc, input) =>
            {
                var (((generators, buildProperties), forward), references) = input;

                // The build integration references the hook (MTP) and the entry point (VSTest takeover), so each has to exist
                // exactly when it is referenced.
                if (!buildProperties.IsTestingPlatform && !buildProperties.EntryPointEnabled)
                {
                    return;
                }

                spc.AddSource(BaselinesHintName, BuildSource(generators, references, buildProperties, forward));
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
        /// <returns>The C# statements that end the generated Main, or <see langword="null"/>.</returns>
        /// <remarks>
        /// The project's own StartupObject decides which type's Main runs, as the compiler would have. Without one, the single
        /// Main in the compilation is used; more than one would have been CS0017, so none is chosen. Top-level statements
        /// compile to <c>Program.&lt;Main&gt;$</c>. An accessible Main is called directly. A private one (C#'s default) or
        /// <c>&lt;Main&gt;$</c> is invoked through reflection, and the original exception is rethrown unwrapped.
        /// </remarks>
        private static string? BuildForwardToOriginalMain(Compilation compilation, string startupObject)
        {
            List<IMethodSymbol> candidates;
            if (!string.IsNullOrWhiteSpace(startupObject))
            {
                var type = compilation.GetTypeByMetadataName(startupObject);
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

            // The return types C# allows for Main besides void: int, Task, and Task<int>.
            var returnType = main.ReturnType;
            var returnsInt = returnType.SpecialType == SpecialType.System_Int32;
            var returnsTask = IsTaskType(returnType, TaskTypeName) && returnType is INamedTypeSymbol { Arity: 0 };
            var returnsTaskOfInt = IsTaskType(returnType, TaskTypeName) &&returnType is INamedTypeSymbol { Arity: 1 } task && task.TypeArguments[0].SpecialType == SpecialType.System_Int32;

            string? result;
            var prefix = string.Empty;
            if (main.DeclaredAccessibility != Accessibility.Private && main.CanBeReferencedByName)
            {
                result = $"{typeName}.{main.Name}({(hasArgs ? "args" : string.Empty)})";
            }
            else
            {
                prefix =
                    $"var original = typeof({typeName}).GetMethod({Literal(main.Name)}, global::System.Reflection.BindingFlags.Static | global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.NonPublic, null, {(hasArgs ? "new[] { typeof(string[]) }" : "global::System.Type.EmptyTypes")}, null);\n" +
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
        /// <param name="generators">The baseline generator calls found in the compilation.</param>
        /// <param name="publicApiReferences">The referenced assemblies marked with <c>BreakdancePublicApi</c>; each gets a writer.</param>
        /// <param name="properties">The MSBuild properties the build integration exposed to the compiler.</param>
        /// <param name="forwardToOriginalMain">The statements that end the VSTest Main, or <see langword="null"/> to return 0.</param>
        /// <returns>The C# source.</returns>
        /// <remarks>
        /// A generator cannot see another generator's output, nor its own, so the Public API writers are emitted here and called
        /// directly instead of being discovered by their <c>[BreakdanceBaseline]</c> attribute. The attribute is still emitted,
        /// for tools that discover baseline methods by reflection.
        /// </remarks>
        private static string BuildSource(ImmutableArray<GeneratorCall> generators, ImmutableArray<PublicApiReference> publicApiReferences, BuildProperties properties, string? forwardToOriginalMain)
        {
            var publicApiWriters = publicApiReferences.Select(reference => (Reference: reference, Method: WriterMethodPrefix + GetIdentifier(reference.AssemblyFileName))).ToList();
            generators = generators.AddRange(publicApiWriters.Select(writer => new GeneratorCall(
                $"{PublicApiWritersTypeName}.{writer.Method}",
                $"global::{BreakdanceNames.AssembliesNamespace}.{PublicApiWritersTypeName}.{writer.Method}(ProjectPath, TargetFramework)",
                PerTfm: true)));

            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable disable");
            sb.AppendLine($"namespace {BreakdanceNames.AssembliesNamespace}");
            sb.AppendLine("{");

            if (properties.IsTestingPlatform)
            {
                // Microsoft.Testing.Platform's generated SelfRegisteredExtensions calls this hook.
                sb.AppendLine("    /// <summary>Registers Breakdance with Microsoft.Testing.Platform.</summary>");
                sb.AppendLine($"    public static class {TestingPlatformHookClassName}");
                sb.AppendLine("    {");
                sb.AppendLine("        /// <summary>Adds the Breakdance extension to the test application.</summary>");
                sb.AppendLine("        public static void AddExtensions(global::Microsoft.Testing.Platform.Builder.ITestApplicationBuilder builder, string[] _)");
                sb.AppendLine($"            => global::Microsoft.Testing.Platform.Builder.BreakdanceTestingPlatformExtensions.AddBreakdance(builder, {BaselinesClassName}.{GenerateBaselinesMethodName});");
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

            if (publicApiWriters.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("    /// <summary>Writes the Public API baselines of the referenced assemblies marked with BreakdancePublicApi.</summary>");
                sb.AppendLine($"    public static class {PublicApiWritersTypeName}");
                sb.AppendLine("    {");
                foreach (var (reference, method) in publicApiWriters)
                {
                    sb.AppendLine($"        /// <summary>Writes Baselines/&lt;tfm&gt;/{Path.GetFileNameWithoutExtension(reference.AssemblyFileName)}.txt from the report of {reference.AssemblyFileName} written at compile time.</summary>");
                    sb.AppendLine($"        [global::{BreakdanceNames.AssembliesNamespace}.{BaselineAttributeShortName}({PerTfmPropertyName} = true)]");
                    sb.AppendLine($"        public static void {method}(string projectPath, string tfm) =>");
                    sb.AppendLine($"            {BreakdanceNames.PublicApiBaselineHelpersTypeName}.WriteReport(projectPath, tfm, {Literal(reference.AssemblyFileName)}, {BreakdanceNames.PublicApiReportsTypeName}.{GetIdentifier(reference.AssemblyFileName)});");
                }

                sb.AppendLine("    }");
            }

            sb.AppendLine();
            sb.AppendLine($"    internal static class {BaselinesClassName}");
            sb.AppendLine("    {");
            sb.AppendLine($"        internal const string TargetFramework = {Literal(properties.TargetFramework)};");
            sb.AppendLine($"        internal const string DefaultTargetFramework = {Literal(properties.DefaultTargetFramework)};");
            sb.AppendLine($"        internal const string ProjectPath = {Literal(properties.ProjectDirectory)};");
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
        /// <returns>The display name and the C# expression that calls the method.</returns>
        /// <remarks>Arguments are matched by name; see <see cref="BaselineMethodParameters"/>.</remarks>
        private static GeneratorCall? DescribeGenerator(IMethodSymbol method, bool perTfm)
        {
            // BreakdanceBaselineAnalyzer reports the unsupported shapes (BREAK1000).
            if (!BaselineMethodParameters.TryGetArguments(method, out var arguments, out _))
            {
                return null;
            }

            var type = method.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var target = method.IsStatic ? type : $"new {type}()";
            var invocation = $"{target}.{method.Name}({arguments})";
            if (IsTaskType(method.ReturnType))
            {
                invocation = "await " + invocation;
            }

            return new GeneratorCall($"{method.ContainingType.Name}.{method.Name}", invocation, perTfm);
        }

        /// <summary>
        /// Finds the Microsoft.Testing.* assemblies older than 2.0 an MTP project references, for BREAK0100.
        /// </summary>
        /// <param name="compilation">The compilation being generated for.</param>
        /// <param name="properties">The MSBuild properties the build integration exposed to the compiler.</param>
        /// <returns>Each distinct <c>Name Version</c> on its own line, or an empty string.</returns>
        /// <remarks>VSTest projects never run on Microsoft.Testing.Platform, so they are exempt.</remarks>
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
        /// <returns>The end of the message, or <see langword="null"/> when the StartupObject is fine or Breakdance did not replace it.</returns>
        private static string? FindStartupObjectProblem(Compilation compilation, BuildProperties properties)
        {
            if (!properties.EntryPointEnabled || string.IsNullOrWhiteSpace(properties.OriginalStartupObject))
            {
                return null;
            }

            return compilation.GetTypeByMetadataName(properties.OriginalStartupObject) switch
            {
                null => "could not be found",
                var type when !type.GetMembers().OfType<IMethodSymbol>().Any(IsEntryPointShape) => "does not contain a suitable static 'Main' method",
                _ => null,
            };
        }

        /// <summary>
        /// Whether a method can be a C# entry point: static, named Main (or <c>&lt;Main&gt;$</c> for top-level statements),
        /// and taking nothing or the argument array.
        /// </summary>
        /// <param name="method">The method to check.</param>
        /// <returns><see langword="true"/> when the method has an entry point's shape.</returns>
        private static bool IsEntryPointShape(IMethodSymbol method) =>
            method.IsStatic && method.Name is MainMethodName or TopLevelMainMethodName && method.Parameters.Length <= 1;

        /// <summary>
        /// Whether a type is <c>System.Threading.Tasks.Task</c>, <c>Task&lt;T&gt;</c>, <c>ValueTask</c>, or <c>ValueTask&lt;T&gt;</c>.
        /// </summary>
        /// <param name="type">The type to check.</param>
        /// <param name="name"><c>Task</c> or <c>ValueTask</c>, or <see langword="null"/> for either.</param>
        /// <returns><see langword="true"/> when the type is one of them, matched by namespace and name rather than display text.</returns>
        private static bool IsTaskType(ITypeSymbol type, string? name = null) =>
            type is INamedTypeSymbol { Name: TaskTypeName or ValueTaskTypeName, ContainingType: null } named
            && (name is null || named.Name == name)
            && named.ContainingNamespace is { Name: "Tasks", ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } };

        /// <summary>
        /// Reads <c>PerTfm</c> from a <c>[BreakdanceBaseline]</c> usage.
        /// </summary>
        /// <param name="attributes">The matching attributes on the method (at most one; the attribute disallows repeats).</param>
        /// <returns>The named argument's value, or <see langword="false"/> when it is not set.</returns>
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
