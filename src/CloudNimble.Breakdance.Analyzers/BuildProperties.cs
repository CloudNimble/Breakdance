using System;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// The MSBuild properties the Breakdance.Assemblies build integration exposes to the compiler.
    /// </summary>
    /// <param name="TargetFramework">The target framework moniker being built (<c>TargetFramework</c>).</param>
    /// <param name="DefaultTargetFramework">The target framework that runs the generators that are not per-TFM.</param>
    /// <param name="IsTestingPlatform">Whether the project runs on Microsoft.Testing.Platform (<c>IsTestingPlatformApplication</c>).</param>
    /// <param name="EntryPointEnabled">Whether the build integration took over the VSTest entry point (<c>BreakdanceEnabled</c>).</param>
    /// <param name="OriginalStartupObject">The project's own StartupObject, captured before the takeover (<c>BreakdanceOriginalStartupObject</c>), or an empty string.</param>
    /// <remarks>
    /// A value type with value equality, so the incremental pipeline can tell when nothing changed. Each property reaches the
    /// compiler through a <c>CompilerVisibleProperty</c> item in <c>Breakdance.Assemblies.props</c>, as the global analyzer
    /// config key <c>build_property.&lt;Name&gt;</c>; the keys below must match those items.
    /// </remarks>
    internal readonly record struct BuildProperties(
        string TargetFramework,
        string DefaultTargetFramework,
        bool IsTestingPlatform,
        bool EntryPointEnabled,
        string OriginalStartupObject)
    {

        #region Fields

        /// <summary>
        /// The key of <c>BreakdanceDefaultTargetFramework</c>, the target framework the developer chose to run the generators that are not per-TFM.
        /// </summary>
        private const string DefaultTargetFrameworkKey = Prefix + "BreakdanceDefaultTargetFramework";

        /// <summary>
        /// The key of <c>BreakdanceEnabled</c>.
        /// </summary>
        private const string EntryPointEnabledKey = Prefix + "BreakdanceEnabled";

        /// <summary>
        /// The key of <c>IsTestingPlatformApplication</c>.
        /// </summary>
        private const string IsTestingPlatformKey = Prefix + "IsTestingPlatformApplication";

        /// <summary>
        /// The key of <c>BreakdanceOriginalStartupObject</c>.
        /// </summary>
        private const string OriginalStartupObjectKey = Prefix + "BreakdanceOriginalStartupObject";

        /// <summary>
        /// The prefix the compiler gives every property passed with <c>CompilerVisibleProperty</c>.
        /// </summary>
        private const string Prefix = "build_property.";

        /// <summary>
        /// The key of <c>RootNamespace</c>.
        /// </summary>
        private const string RootNamespaceKey = Prefix + "RootNamespace";

        /// <summary>
        /// The key of <c>TargetFramework</c>.
        /// </summary>
        private const string TargetFrameworkKey = Prefix + "TargetFramework";

        /// <summary>
        /// The key of <c>BreakdanceTargetFrameworks</c>, the project's target frameworks as a semicolon-separated list.
        /// </summary>
        private const string TargetFrameworksKey = Prefix + "BreakdanceTargetFrameworks";

        #endregion

        #region Public Methods

        /// <summary>
        /// Reads the project's root namespace.
        /// </summary>
        /// <param name="options">The global analyzer config options.</param>
        /// <returns>
        /// The namespace, or an empty string when the property is missing (the generated test then goes in the global namespace).
        /// </returns>
        public static string GetRootNamespace(AnalyzerConfigOptions options) => Get(options, RootNamespaceKey);

        /// <summary>
        /// Reads the target framework being built.
        /// </summary>
        /// <param name="options">The global analyzer config options.</param>
        /// <returns>
        /// The moniker, such as <c>net10.0</c>, or an empty string when the property is missing.
        /// </returns>
        public static string GetTargetFramework(AnalyzerConfigOptions options) => Get(options, TargetFrameworkKey);

        /// <summary>
        /// Reads the project's target frameworks.
        /// </summary>
        /// <param name="options">The global analyzer config options.</param>
        /// <returns>
        /// The semicolon-separated monikers, or an empty string when the property is missing.
        /// </returns>
        public static string GetTargetFrameworks(AnalyzerConfigOptions options) => Get(options, TargetFrameworksKey);

        /// <summary>
        /// Reads every property from the global analyzer config options.
        /// </summary>
        /// <param name="options">The global analyzer config options.</param>
        /// <returns>
        /// The build properties.
        /// </returns>
        public static BuildProperties Read(AnalyzerConfigOptions options)
        {
            var targetFramework = GetTargetFramework(options);
            return new(
                targetFramework,
                DefaultTargetFrameworkResolver.Resolve(Get(options, DefaultTargetFrameworkKey), GetTargetFrameworks(options), targetFramework),
                IsTrue(options, IsTestingPlatformKey),
                IsTrue(options, EntryPointEnabledKey),
                Get(options, OriginalStartupObjectKey));
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reads one property.
        /// </summary>
        /// <param name="options">The global analyzer config options.</param>
        /// <param name="key">The property's analyzer config key.</param>
        /// <returns>
        /// The value, or an empty string when the property is missing.
        /// </returns>
        private static string Get(AnalyzerConfigOptions options, string key) =>
            options.TryGetValue(key, out var value) ? value : string.Empty;

        /// <summary>
        /// Reads a boolean property the way MSBuild conditions compare it: <c>true</c> in any case.
        /// </summary>
        /// <param name="options">The global analyzer config options.</param>
        /// <param name="key">The property's analyzer config key.</param>
        /// <returns>
        /// <see langword="true"/> if the value is <c>true</c>; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsTrue(AnalyzerConfigOptions options, string key) =>
            string.Equals(Get(options, key), bool.TrueString, StringComparison.OrdinalIgnoreCase);

        #endregion

    }

}
