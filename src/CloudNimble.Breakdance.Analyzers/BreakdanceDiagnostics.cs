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
        /// BREAK1102: a type that contains a baseline generator method is not <c>partial</c>, so generated wrappers land on a peer type.
        /// </summary>
        /// <remarks>
        /// Info, not a warning, so <c>TreatWarningsAsErrors</c> does not fail the build. Static and file-local types are left
        /// alone: wrappers cannot land on them even when they are <c>partial</c>.
        /// </remarks>
        public static readonly DiagnosticDescriptor BaselineDeclaringTypeNotPartial = new(
            "BREAK1102",
            "Baseline method's class is not partial",
            "The class '{0}' has a [BreakdanceBaseline] method and is not partial. Make '{0}' partial.",
            GeneratorsCategory,
            DiagnosticSeverity.Info,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK1100: a baseline generator method, or a type that contains it, is private or protected, so the generated code cannot call it.
        /// </summary>
        /// <remarks>
        /// The rule is <see cref="BaselineMethodTarget"/>. Internal is enough: the generated code is compiled into the same assembly.
        /// </remarks>
        public static readonly DiagnosticDescriptor BaselineMethodInaccessible = new(
            "BREAK1100",
            "Inaccessible baseline method",
            "The baseline method '{0}' cannot be called, because {1} is {2}. Make {1} public.",
            GeneratorsCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK1001: a baseline generator method returns a value Breakdance does not use.
        /// </summary>
        /// <remarks>
        /// The method still runs. The fix names <c>Task</c> for an awaitable return type and <c>void</c> otherwise.
        /// </remarks>
        public static readonly DiagnosticDescriptor BaselineMethodReturnsValue = new(
            "BREAK1001",
            "Baseline method returns a value",
            "The baseline method '{0}' returns {1}, which Breakdance does not use. Change the return type to {2}.",
            GeneratorsCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK1101: Breakdance cannot call a baseline generator method, because it cannot create its type or supply its type arguments.
        /// </summary>
        /// <remarks>
        /// The rule is <see cref="BaselineMethodTarget"/>.
        /// </remarks>
        public static readonly DiagnosticDescriptor BaselineMethodTypeNotCreatable = new(
            "BREAK1101",
            "Baseline method Breakdance cannot call",
            "The baseline method '{0}' cannot be called, because {1}. Make it a non-generic static method of a non-generic class.",
            GeneratorsCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>
        /// The category of the entry points band, <c>BREAK2000</c> to <c>BREAK2999</c>.
        /// </summary>
        public const string EntryPointCategory = "Breakdance.EntryPoint";

        /// <summary>
        /// The category of the baseline generators band, <c>BREAK1000</c> to <c>BREAK1999</c>.
        /// </summary>
        public const string GeneratorsCategory = "Breakdance.Generators";

        /// <summary>
        /// BREAK5105: a WebAssembly Headless test asserts <c>CircuitProbe</c> activity.
        /// </summary>
        public static readonly DiagnosticDescriptor HeadlessCircuitOnWebAssembly = new(
            "BREAK5105",
            "Circuit assertions on a WebAssembly test",
            "The class '{0}' asserts CircuitProbe activity, which tracks Interactive Server. Remove the Circuit assertions from this WebAssembly test.",
            UsageCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        /// <summary>
        /// BREAK5102: a Headless test class never calls <c>TestSetupAsync</c>.
        /// </summary>
        public static readonly DiagnosticDescriptor HeadlessMissingAsyncSetup = new(
            "BREAK5102",
            "Headless test never calls TestSetupAsync",
            "The class '{0}' never starts the Headless host. Call TestSetupAsync from an async [TestInitialize] method.",
            UsageCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        /// <summary>
        /// BREAK5100: a Headless MSTest class is missing <c>[DoNotParallelize]</c>.
        /// </summary>
        public static readonly DiagnosticDescriptor HeadlessMissingDoNotParallelize = new(
            "BREAK5100",
            "Headless test class is missing DoNotParallelize",
            "The class '{0}' starts Kestrel and shares process-wide circuit timing. Add [DoNotParallelize] to the class.",
            UsageCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        /// <summary>
        /// BREAK5104: Headless host configuration runs inside a test method.
        /// </summary>
        public static readonly DiagnosticDescriptor HeadlessModeConfiguredInTest = new(
            "BREAK5104",
            "Headless host is configured in a test method",
            "The method '{0}' configures the Headless host after tests can run. Move {1} to the constructor.",
            UsageCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        /// <summary>
        /// BREAK5101: a Headless test calls sync <c>TestSetup</c> or <c>TestTearDown</c>.
        /// </summary>
        public static readonly DiagnosticDescriptor HeadlessSyncSetup = new(
            "BREAK5101",
            "Headless test calls TestSetup synchronously",
            "The class '{0}' calls {1}, which blocks the thread on the async Headless host. Call {2} from an async test lifecycle method.",
            UsageCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        /// <summary>
        /// BREAK5103: WebAssembly or Auto is armed without <c>UseClientAssembly</c>.
        /// </summary>
        public static readonly DiagnosticDescriptor HeadlessWasmWithoutClient = new(
            "BREAK5103",
            "Headless mode has no Client assembly",
            "The class '{0}' arms {1} without a Client assembly. Call UseClientAssembly<TClient>({1}) in the constructor.",
            UsageCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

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
        /// BREAK5401: code uses MSTest's <c>TestContext</c> type as an instance.
        /// </summary>
        public static readonly DiagnosticDescriptor TestContextInstanceAccess = new(
            "BREAK5401",
            "Use CurrentTestContext",
            "The access '{0}' uses MSTest's TestContext as an instance. Change it to CurrentTestContext.",
            UsageCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK5400: a Breakdance test class declares MSTest's <c>TestContext</c> property.
        /// </summary>
        public static readonly DiagnosticDescriptor TestContextProperty = new(
            "BREAK5400",
            "Remove the TestContext property",
            "The class '{0}' declares MSTest's TestContext property. Remove it and read CurrentTestContext.",
            UsageCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        /// BREAK7005: a synchronous caller uses <c>AspNetCoreTestHelpers.GetTestableHttpServer</c>.
        /// </summary>
        /// <remarks>
        /// The compiler reports BREAK7004 for every call. <see cref="BreakdanceTestableHttpServerSuppressor"/> hides that
        /// warning when the caller is synchronous, and this diagnostic takes its place. The code fix makes the caller
        /// <c>async</c> and awaits <c>GetTestableHttpServerAsync</c>.
        /// </remarks>
        public static readonly DiagnosticDescriptor TestableHttpServerSyncCaller = new(
            "BREAK7005",
            "Make this async",
            "The caller '{0}' calls GetTestableHttpServer synchronously. Make it async and await GetTestableHttpServerAsync.",
            LifecycleCategory,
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
        /// BREAK2100: a Microsoft.Testing.Platform project's Main never registers Breakdance, so <c>--breakdance-generate</c> is rejected.
        /// </summary>
        /// <remarks>
        /// Reported at the end of the compilation, by <see cref="BreakdanceTestingPlatformEntryPointAnalyzer"/>.
        /// </remarks>
        public static readonly DiagnosticDescriptor MtpMainDoesNotRegisterBreakdance = new(
            "BREAK2100",
            "Main does not register Breakdance",
            "The Main in '{0}' does not register Breakdance with Microsoft.Testing.Platform, so baselines cannot be generated. Call BreakdanceForMtp.AddExtensions(builder, args) in Main.",
            EntryPointCategory,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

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
        /// BREAK3002: a valid BreakdancePublicApi filter selects no public type of its assembly, so the report is empty.
        /// </summary>
        /// <remarks>
        /// The generated test would only fail at run time, so the build says why. The assembly's baseline writer is still
        /// generated, and also throws, because an empty baseline would pass for any assembly with no public types.
        /// </remarks>
        public static readonly DiagnosticDescriptor PublicApiFilterSelectsNoType = new(
            "BREAK3002",
            "BreakdancePublicApi filter selects no public type",
            "The BreakdancePublicApi value '{0}' selects no public type of {1}, so its Public API test can only fail. Change the value to match the full name of at least one public type.",
            PublicApiCategory,
            DiagnosticSeverity.Warning,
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
        /// BREAK7002: the project file adds the obsolete <c>[BreakdanceTestAssembly]</c> through an <c>&lt;AssemblyAttribute&gt;</c> item.
        /// </summary>
        /// <remarks>
        /// The attribute's own <c>[Obsolete(DiagnosticId = "BREAK7002")]</c> already fails the build, but the compiler reports
        /// that in the assembly info file MSBuild generates under <c>obj</c>, where no fix can be applied. This descriptor reports
        /// the same id once on a source file the developer can edit, where the code fix removes the item from the project file.
        /// It appears in the IDE only: the command-line compiler runs no analyzers on a compilation that already has errors.
        /// </remarks>
        public static readonly DiagnosticDescriptor TestAssemblyAttributeInProjectFile = new(
            "BREAK7002",
            "The project file adds [BreakdanceTestAssembly]",
            "The project file adds [BreakdanceTestAssembly] with an AssemblyAttribute item, and Breakdance no longer reads that attribute. Remove the AssemblyAttribute item from the project file.",
            LifecycleCategory,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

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

        /// <summary>
        /// The category of the usage band, <c>BREAK5000</c> to <c>BREAK5999</c>.
        /// </summary>
        public const string UsageCategory = "Breakdance.Usage";

        #endregion

    }

}
