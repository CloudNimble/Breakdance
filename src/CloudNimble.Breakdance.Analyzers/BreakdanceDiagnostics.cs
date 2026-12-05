using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// The diagnostics reported by the Breakdance source generators and analyzers.
    /// </summary>
    /// <remarks>
    /// Ids follow <c>specs/03-diagnostic-ids.md</c>: the thousands digit is the band, and every descriptor has its band's
    /// category, so <c>.editorconfig</c> can set the severity of a whole band.
    /// </remarks>
    public static class BreakdanceDiagnostics
    {

        #region Fields

        /// <summary>
        /// The category of the entry points band, <c>BREAK2000</c> to <c>BREAK2999</c>.
        /// </summary>
        public const string EntryPointCategory = "Breakdance.EntryPoint";

        /// <summary>
        /// The category of the baseline generators band, <c>BREAK1000</c> to <c>BREAK1999</c>.
        /// </summary>
        public const string GeneratorsCategory = "Breakdance.Generators";

        /// <summary>
        /// BREAK0400: the project compiles with a C# version older than <see cref="BreakdanceLanguageVersionAnalyzer.MinimumLanguageVersion"/>.
        /// </summary>
        public static readonly DiagnosticDescriptor LanguageVersionTooLow = new(
            "BREAK0400",
            "C# version below Breakdance's minimum",
            "The project compiles with C# {0}, but Breakdance requires at least C# {1}. Set <LangVersion>{1}</LangVersion> in the project file.",
            SetupCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK7001: a class derives from <c>BreakdanceMSTestBase</c>, which Breakdance replaced with the generated <c>CurrentTestContext</c>.
        /// </summary>
        /// <remarks>
        /// Reported by an analyzer rather than an <c>[Obsolete]</c> id, so <c>dotnet format analyzers</c>, and with it
        /// <c>dotnet breakdance upgrade</c>, can apply the code fix to a whole solution.
        /// </remarks>
        public static readonly DiagnosticDescriptor LegacyMSTestBase = new(
            "BREAK7001",
            "BreakdanceMSTestBase is obsolete",
            "The class '{0}' derives from BreakdanceMSTestBase, which Breakdance no longer needs. Derive from BreakdanceTestBase and use CurrentTestContext, which Breakdance generates in every test project.",
            LifecycleCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// The category of the API lifecycle band, <c>BREAK7000</c> to <c>BREAK7999</c>.
        /// </summary>
        public const string LifecycleCategory = "Breakdance.Lifecycle";

        /// <summary>
        /// BREAK0100: a Microsoft.Testing.Platform test project references a Microsoft.Testing.* assembly older than 2.0.
        /// </summary>
        public static readonly DiagnosticDescriptor MtpV1NotSupported = new(
            "BREAK0100",
            "Microsoft.Testing.Platform 1.x reference",
            "Breakdance requires Microsoft.Testing.Platform 2.0, but the project references '{0}'. Update the test framework packages to versions built on Microsoft.Testing.Platform 2.",
            SetupCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK2001: the project's own StartupObject names a type that cannot be found or has no suitable static Main.
        /// </summary>
        /// <remarks>
        /// Breakdance replaces StartupObject in VSTest test projects, which hides the compiler's own CS1555 and CS1558.
        /// This diagnostic reports the same problem against the value the project configured.
        /// </remarks>
        public static readonly DiagnosticDescriptor OriginalStartupObjectInvalid = new(
            "BREAK2001",
            "StartupObject without an entry point",
            "The project's StartupObject '{0}' {1}. Set StartupObject to a type with a static Main.",
            EntryPointCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>
        /// The category of the Public API baselines band, <c>BREAK3000</c> to <c>BREAK3999</c>.
        /// </summary>
        public const string PublicApiCategory = "Breakdance.PublicApi";

        /// <summary>
        /// BREAK3001: an assembly marked with BreakdancePublicApi is not one of the project's references, so no report can be read.
        /// </summary>
        public static readonly DiagnosticDescriptor PublicApiAssemblyNotReferenced = new(
            "BREAK3001",
            "Public API assembly is not referenced",
            "The Public API of {0} cannot be read, because the project does not reference that assembly. Reference the assembly that declares the marked type.",
            PublicApiCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK3000: a BreakdancePublicApi metadata value or attribute filter is malformed.
        /// </summary>
        public static readonly DiagnosticDescriptor PublicApiFilterInvalid = new(
            "BREAK3000",
            "Invalid BreakdancePublicApi value",
            "The BreakdancePublicApi value '{0}' for {1} is not valid: {2}. Use 'Assembly' for every public type, otherwise comma-separated full type names where '*' matches any characters.",
            PublicApiCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK3100: the generic BreakdancePublicApi attribute is used in a project that targets .NET Framework.
        /// </summary>
        public static readonly DiagnosticDescriptor PublicApiGenericAttributeOnNetFramework = new(
            "BREAK3100",
            "Generic BreakdancePublicApi attribute on .NET Framework",
            "The project targets {0}, where [BreakdancePublicApi<{1}>] on a test class keeps MSTest from discovering any test in the assembly. Use [BreakdancePublicApi(typeof({1}))].",
            PublicApiCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK0201: a reference is marked with BreakdancePublicApi, but more than one supported test framework is referenced.
        /// </summary>
        public static readonly DiagnosticDescriptor PublicApiMultipleTestFrameworks = new(
            "BREAK0201",
            "More than one test framework for Public API tests",
            "No Public API test was generated for {0}, because the project references more than one test framework ({1}). Reference a single test framework in this project.",
            SetupCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK3101: the non-generic BreakdancePublicApi attribute is used in a project that does not target .NET Framework.
        /// </summary>
        public static readonly DiagnosticDescriptor PublicApiNonGenericAttributeNotNeeded = new(
            "BREAK3101",
            "Non-generic BreakdancePublicApi attribute without .NET Framework",
            "The project does not target .NET Framework, which is the only reason for [BreakdancePublicApi(typeof({0}))]. Use [BreakdancePublicApi<{0}>].",
            PublicApiCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK0200: a reference is marked with BreakdancePublicApi, but no supported test framework is referenced.
        /// </summary>
        public static readonly DiagnosticDescriptor PublicApiNoTestFramework = new(
            "BREAK0200",
            "No test framework for Public API tests",
            "No Public API test was generated for {0}, because the project references no supported test framework. Reference one of MSTest, NUnit, TUnit, xUnit.",
            SetupCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK0202: a TUnit project marks an assembly only with the BreakdancePublicApi attribute, and the symbol that compiles
        /// the TUnit test is not defined.
        /// </summary>
        public static readonly DiagnosticDescriptor PublicApiTUnitSymbolMissing = new(
            "BREAK0202",
            "BREAKDANCE_PUBLICAPI_TUNIT is not defined",
            "No Public API test was generated for {0}, because TUnit discovers it only when BREAKDANCE_PUBLICAPI_TUNIT is defined. Add <DefineConstants>$(DefineConstants);BREAKDANCE_PUBLICAPI_TUNIT</DefineConstants> to the project file.",
            SetupCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// The category of the project setup band, <c>BREAK0100</c> to <c>BREAK0999</c>.
        /// </summary>
        public const string SetupCategory = "Breakdance.Setup";

        /// <summary>
        /// BREAK1000: a baseline generator method has parameters Breakdance cannot supply, so it is never called.
        /// </summary>
        /// <remarks>
        /// The rule is <see cref="BaselineMethodParameters"/>.
        /// </remarks>
        public static readonly DiagnosticDescriptor UnsupportedBaselineParameters = new(
            "BREAK1000",
            "Unsupported baseline method parameters",
            "The baseline method '{0}' cannot be called: {1}. Use at most two string parameters, one named 'tfm' for the target framework and one for the project directory.",
            GeneratorsCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        #endregion

    }

}
