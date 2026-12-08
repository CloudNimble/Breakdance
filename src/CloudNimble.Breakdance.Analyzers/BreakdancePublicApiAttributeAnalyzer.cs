using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Checks each <c>BreakdancePublicApi</c> attribute: its filter, and whether its form suits the project's target frameworks.
    /// </summary>
    /// <remarks>
    /// <para>
    /// With a generic attribute on a test class, MSTest discovers no tests in the assembly on .NET Framework 4.8, so a project
    /// that targets any .NET Framework version must use <c>[BreakdancePublicApi(typeof(T))]</c> (BREAK3100). A project that
    /// targets no .NET Framework version should use <c>[BreakdancePublicApi&lt;T&gt;]</c> (BREAK3101).
    /// </para>
    /// <para>
    /// The decision uses every target framework of the project (<c>BreakdanceTargetFrameworks</c>), not only the one being
    /// compiled, so a project that targets <c>net48;net10.0</c> gets the same answer in both builds.
    /// </para>
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdancePublicApiAttributeAnalyzer : DiagnosticAnalyzer
    {

        #region Fields

        /// <summary>
        /// The name of .NET Framework's core library, which no other runtime's core library has.
        /// </summary>
        private const string NetFrameworkCoreLibraryName = "mscorlib";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
            BreakdanceDiagnostics.PublicApiFilterInvalid,
            BreakdanceDiagnostics.PublicApiGenericAttributeOnNetFramework,
            BreakdanceDiagnostics.PublicApiNonGenericAttributeNotNeeded);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            context.RegisterCompilationStartAction(static start =>
            {
                if (!BreakdancePublicApiGenerator.HasType(start.Compilation, PublicApiAttributes.GenericAttributeName)
                    && !BreakdancePublicApiGenerator.HasType(start.Compilation, PublicApiAttributes.NonGenericAttributeName))
                {
                    return;
                }

                var netFramework = FindNetFramework(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions, start.Compilation);
                start.RegisterSymbolAction(symbolContext => AnalyzeType(symbolContext, netFramework), SymbolKind.NamedType);
            });
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reports the problems with each <c>BreakdancePublicApi</c> attribute on a type.
        /// </summary>
        /// <param name="context">The symbol analysis context for one type.</param>
        /// <param name="netFramework">The project's first .NET Framework target framework, or <see langword="null"/> when it targets none.</param>
        private static void AnalyzeType(SymbolAnalysisContext context, string? netFramework)
        {
            foreach (var attribute in context.Symbol.GetAttributes())
            {
                if (PublicApiAttributes.GetMarkedType(attribute, out var isGeneric) is not { } markedType)
                {
                    continue;
                }

                var reference = PublicApiAttributes.Read(attribute, markedType, context.Compilation);
                var location = attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? context.Symbol.Locations.FirstOrDefault();
                var typeName = markedType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

                var problem = BreakdancePublicApiGenerator.ValidateFilter(reference.Filter);
                if (problem is not null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiFilterInvalid, location, reference.Filter, reference.AssemblyFileName, problem));
                }

                if (isGeneric && netFramework is not null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiGenericAttributeOnNetFramework, location, netFramework, typeName));
                }
                else if (!isGeneric && netFramework is null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(BreakdanceDiagnostics.PublicApiNonGenericAttributeNotNeeded, location, typeName));
                }
            }
        }

        /// <summary>
        /// Finds the first .NET Framework target framework of the project.
        /// </summary>
        /// <param name="options">The build properties the Breakdance build integration passes to the compiler.</param>
        /// <param name="compilation">The compilation, used when the build properties are not available.</param>
        /// <returns>
        /// The moniker, such as <c>net48</c>, or <see langword="null"/> when the project targets no .NET Framework version.
        /// </returns>
        /// <remarks>
        /// Reads <c>BreakdanceTargetFrameworks</c>, then <c>TargetFramework</c>. Without either, a compilation whose core
        /// library is <c>mscorlib</c> is taken to be .NET Framework.
        /// </remarks>
        private static string? FindNetFramework(AnalyzerConfigOptions options, Compilation compilation)
        {
            var monikers = DefaultTargetFrameworkResolver.ParseTargetFrameworks(BuildProperties.GetTargetFrameworks(options), BuildProperties.GetTargetFramework(options));

            if (monikers.Count == 0)
            {
                return compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly?.Name == NetFrameworkCoreLibraryName ? ".NET Framework" : null;
            }

            return monikers.FirstOrDefault(DefaultTargetFrameworkResolver.IsNetFramework);
        }

        #endregion

    }

}
