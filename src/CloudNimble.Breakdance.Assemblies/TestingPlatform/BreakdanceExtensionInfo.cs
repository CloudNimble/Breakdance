namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// The identity Breakdance reports to Microsoft.Testing.Platform.
    /// </summary>
    internal static class BreakdanceExtensionInfo
    {

        #region Fields

        /// <summary>
        /// The extension description shown by Microsoft.Testing.Platform.
        /// </summary>
        internal const string Description = "Generates Breakdance baselines.";

        /// <summary>
        /// The extension name shown by Microsoft.Testing.Platform.
        /// </summary>
        internal const string DisplayName = "Breakdance";

        /// <summary>
        /// The command-line option that runs the baseline generators, without its leading dashes.
        /// </summary>
        internal const string GenerateOptionName = "breakdance-generate";

        /// <summary>
        /// The unique identifier of the extension.
        /// </summary>
        internal const string Uid = "Breakdance";

        /// <summary>
        /// The extension version: the version of the Breakdance.Assemblies assembly.
        /// </summary>
        internal static readonly string Version = typeof(BreakdanceExtensionInfo).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";

        #endregion

    }

}
