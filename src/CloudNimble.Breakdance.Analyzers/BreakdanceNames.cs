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
        /// The namespace of the attributes and runtime helpers in <c>Breakdance.Assemblies</c>.
        /// </summary>
        public const string AssembliesNamespace = "CloudNimble.Breakdance.Assemblies";

        /// <summary>
        /// The namespace of every type the generators emit.
        /// </summary>
        public const string GeneratedNamespace = "Breakdance.Generated";

        /// <summary>
        /// The fully qualified name of the runtime helper that writes and reads Public API baselines.
        /// </summary>
        public const string PublicApiBaselineHelpersTypeName = "global::" + AssembliesNamespace + ".PublicApiBaselineHelpers";

        #endregion

    }

}
