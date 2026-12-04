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
        /// The fully qualified name of the runtime helper that writes and reads Public API baselines.
        /// </summary>
        public const string PublicApiBaselineHelpersTypeName = "global::" + AssembliesNamespace + ".PublicApiBaselineHelpers";

        #endregion

    }

}
