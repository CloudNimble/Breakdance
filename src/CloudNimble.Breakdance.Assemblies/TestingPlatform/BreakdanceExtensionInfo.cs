namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Provides the identity Breakdance reports to Microsoft.Testing.Platform. This class cannot be inherited.
    /// </summary>
    internal static class BreakdanceExtensionInfo
    {

        #region Fields

        /// <summary>
        /// Represents the extension description shown by Microsoft.Testing.Platform.
        /// </summary>
        internal const string Description = "Generates Breakdance baselines.";

        /// <summary>
        /// Represents the extension name shown by Microsoft.Testing.Platform.
        /// </summary>
        internal const string DisplayName = "Breakdance";

        /// <summary>
        /// Represents the command-line option that runs the baseline generators, without its leading dashes.
        /// </summary>
        internal const string GenerateOptionName = "breakdance-generate";

        /// <summary>
        /// Represents the unique identifier of the extension.
        /// </summary>
        internal const string Uid = "Breakdance";

        /// <summary>
        /// Represents the extension version: the version of the Breakdance.Assemblies assembly, or <c>0.0.0.0</c> when it has
        /// none.
        /// </summary>
        internal static readonly string Version = typeof(BreakdanceExtensionInfo).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";

        #endregion

    }

}
