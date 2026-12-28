namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Names that more than one generator, analyzer, or code fix matches on or emits.
    /// </summary>
    /// <remarks>
    /// A name used by one class only is a private constant of that class. The analyzer assembly cannot reference
    /// <c>Breakdance.Assemblies</c>, so the names of its types are written here instead of taken with <c>nameof</c>.
    /// </remarks>
    internal static class BreakdanceNames
    {

        #region Fields

        /// <summary>
        /// The namespace of the attributes and runtime helpers in <c>Breakdance.Assemblies</c>, and of every type the generators
        /// emit, so anything that imports the namespace sees the generated types too.
        /// </summary>
        /// <remarks>
        /// Generated extension methods are the exception: they go in the namespace of the type they extend, as the extension rule in
        /// <c>CLAUDE.md</c> requires.
        /// </remarks>
        public const string AssembliesNamespace = "CloudNimble.Breakdance.Assemblies";

        /// <summary>
        /// The namespace of <c>AspNetCoreHeadlessBreakdanceTestBase</c>.
        /// </summary>
        public const string AspNetCoreHeadlessNamespace = "CloudNimble.Breakdance.AspNetCore.Headless";

        /// <summary>
        /// The metadata name of the Kestrel + Starling test base.
        /// </summary>
        public const string AspNetCoreHeadlessTestBaseTypeName = AspNetCoreHeadlessNamespace + ".AspNetCoreHeadlessBreakdanceTestBase";

        /// <summary>
        /// The namespace of the Blazor Headless test base, <c>InteractiveMode</c>, and <c>CircuitAssertions</c>.
        /// </summary>
        public const string BlazorHeadlessNamespace = "CloudNimble.Breakdance.Blazor.Headless";

        /// <summary>
        /// The short name of the Blazor Headless test base, used for both the non-generic type and <c>TRoot</c> generic.
        /// </summary>
        public const string BlazorHeadlessTestBaseName = "BlazorHeadlessBreakdanceTestBase";

        /// <summary>
        /// The metadata name of the non-generic Blazor Headless test base.
        /// </summary>
        public const string BlazorHeadlessTestBaseTypeName = BlazorHeadlessNamespace + "." + BlazorHeadlessTestBaseName;

        /// <summary>
        /// The metadata name of <c>BlazorHeadlessBreakdanceTestBase&lt;TRoot&gt;</c>.
        /// </summary>
        public const string BlazorHeadlessTestBaseGenericTypeName = BlazorHeadlessTestBaseTypeName + "`1";

        /// <summary>
        /// The metadata name of <c>CircuitAssertions</c>.
        /// </summary>
        public const string CircuitAssertionsTypeName = BlazorHeadlessNamespace + ".CircuitAssertions";

        /// <summary>
        /// The generated helper that wrapper tests read to decide whether generation was requested.
        /// </summary>
        public const string GenerateClassName = "BreakdanceGenerate";

        /// <summary>
        /// The fully qualified name of <see cref="GenerateClassName"/>.
        /// </summary>
        public const string GenerateTypeName = "global::" + AssembliesNamespace + "." + GenerateClassName;

        /// <summary>
        /// The metadata name of <c>InteractiveMode</c>.
        /// </summary>
        public const string InteractiveModeTypeName = BlazorHeadlessNamespace + ".InteractiveMode";

        /// <summary>
        /// The generated class that registers Breakdance with Microsoft.Testing.Platform. <c>Breakdance.Assemblies.targets</c>
        /// names it in a <c>TestingPlatformBuilderHook</c> item, and a hand-written Main can call it.
        /// </summary>
        public const string MtpHookClassName = "BreakdanceForMtp";

        /// <summary>
        /// The method of <see cref="MtpHookClassName"/> that registers Breakdance. Microsoft.Testing.Platform's generated
        /// <c>SelfRegisteredExtensions</c> calls every hook by this name, so it cannot change.
        /// </summary>
        public const string MtpHookMethodName = "AddExtensions";

        /// <summary>
        /// The fully qualified metadata name of <see cref="MtpHookClassName"/>.
        /// </summary>
        public const string MtpHookTypeName = AssembliesNamespace + "." + MtpHookClassName;

        /// <summary>
        /// The fully qualified name of the runtime helper that writes and reads Public API baselines.
        /// </summary>
        public const string PublicApiBaselineHelpersTypeName = "global::" + AssembliesNamespace + ".PublicApiBaselineHelpers";

        /// <summary>
        /// The generated class that holds Public API verification tests and the Public API baseline writer.
        /// </summary>
        public const string PublicApiBaselinesClassName = "BreakdanceBaselines_PublicApi";

        /// <summary>
        /// The name of the generated class that holds the Public API reports.
        /// </summary>
        public const string PublicApiReportsClassName = "BreakdancePublicApiReports";

        /// <summary>
        /// The fully qualified name of the generated class that holds each marked assembly's Public API report, one constant per
        /// assembly, named by <c>BreakdancePublicApiGenerator.GetIdentifier</c>.
        /// </summary>
        public const string PublicApiReportsTypeName = "global::" + AssembliesNamespace + "." + PublicApiReportsClassName;

        #endregion

    }

}
