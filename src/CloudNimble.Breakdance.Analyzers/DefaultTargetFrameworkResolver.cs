using System;
using System.Collections.Generic;
using System.Linq;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Decides which of a project's target frameworks runs the baseline generators that are not per-TFM.
    /// </summary>
    public static class DefaultTargetFrameworkResolver
    {

        #region Fields

        /// <summary>
        /// The moniker prefix of .NET Core 1.0 through 3.1.
        /// </summary>
        private const string NetCoreAppPrefix = "netcoreapp";

        /// <summary>
        /// The moniker prefix of .NET Framework and of .NET 5 and later, told apart by whether the version has a dot.
        /// </summary>
        private const string NetPrefix = "net";

        /// <summary>
        /// The moniker prefix of .NET Standard.
        /// </summary>
        private const string NetStandardPrefix = "netstandard";

        #endregion

        #region Public Methods

        /// <summary>
        /// Determines whether a target framework moniker names .NET Framework.
        /// </summary>
        /// <param name="moniker">The short moniker, such as <c>net48</c>, <c>net10.0</c>, or <c>netstandard2.0</c>.</param>
        /// <returns>
        /// <see langword="true"/> for .NET Framework monikers such as <c>net48</c> and <c>net472</c>; otherwise, <see langword="false"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// IsNetFramework("net48");          // true
        /// IsNetFramework("net10.0");        // false
        /// IsNetFramework("netstandard2.0"); // false
        /// </code>
        /// </example>
        public static bool IsNetFramework(string moniker)
        {
            if (string.IsNullOrWhiteSpace(moniker))
            {
                return false;
            }

            var (family, version) = Rank(moniker.Trim());
            return family == 0 && version.Major > 0;
        }

        /// <summary>
        /// Returns the preferred target framework when the project builds it, and otherwise the project's highest target framework.
        /// </summary>
        /// <param name="preferred">
        /// The preferred moniker: <c>BreakdanceDefaultTargetFramework</c>, which defaults to the TFM of the .NET SDK doing the build.
        /// </param>
        /// <param name="targetFrameworks">
        /// The project's target frameworks, separated by commas or semicolons (<c>BreakdanceTargetFrameworks</c>); empty for
        /// single-TFM projects.
        /// </param>
        /// <param name="targetFramework">The <c>TargetFramework</c> being built, used when <paramref name="targetFrameworks"/> is empty.</param>
        /// <returns>
        /// The moniker that runs the generators that are not per-TFM, or an empty string when nothing is known.
        /// </returns>
        /// <example>
        /// <code>
        /// Resolve("net10.0", "net48;net10.0;net11.0", "net48"); // "net10.0"
        /// Resolve("net12.0", "net48;net10.0;net11.0", "net48"); // "net11.0"
        /// Resolve("net10.0", "", "net8.0");                      // "net8.0"
        /// </code>
        /// </example>
        /// <remarks>
        /// Monikers are compared case-insensitively. "Highest" ranks modern .NET (<c>net5.0</c> and later, <c>netcoreapp</c>)
        /// above .NET Standard above .NET Framework, then by version. Platform suffixes such as <c>-windows</c> are ignored for
        /// ranking.
        /// </remarks>
        public static string Resolve(string preferred, string targetFrameworks, string targetFramework)
        {
            var frameworks = ParseTargetFrameworks(targetFrameworks, targetFramework);
            if (frameworks.Count == 0)
            {
                return string.Empty;
            }

            var match = frameworks.FirstOrDefault(tfm => string.Equals(tfm, preferred?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }

            return frameworks
                .Select(tfm => (Moniker: tfm, Rank: Rank(tfm)))
                .OrderByDescending(entry => entry.Rank.Family)
                .ThenByDescending(entry => entry.Rank.Version)
                .First()
                .Moniker;
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Reads a project's target frameworks.
        /// </summary>
        /// <param name="targetFrameworks">The monikers, separated by commas or semicolons (<c>BreakdanceTargetFrameworks</c>).</param>
        /// <param name="targetFramework">The <c>TargetFramework</c> being built, used when <paramref name="targetFrameworks"/> is empty.</param>
        /// <returns>
        /// The trimmed monikers, or an empty list when neither property is set.
        /// </returns>
        internal static List<string> ParseTargetFrameworks(string? targetFrameworks, string? targetFramework)
        {
            var frameworks = new List<string>();
            foreach (var moniker in (targetFrameworks ?? string.Empty).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (moniker.Trim() is { Length: > 0 } trimmed)
                {
                    frameworks.Add(trimmed);
                }
            }

            if (frameworks.Count == 0 && !string.IsNullOrWhiteSpace(targetFramework))
            {
                frameworks.Add(targetFramework!.Trim());
            }

            return frameworks;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Parses a short target framework moniker into a family (2 = modern .NET, 1 = .NET Standard, 0 = .NET Framework,
        /// -1 = unknown) and a version.
        /// </summary>
        /// <param name="moniker">The moniker, such as <c>net10.0</c>, <c>netstandard2.0</c>, or <c>net48</c>.</param>
        /// <returns>
        /// The family and version.
        /// </returns>
        private static (int Family, Version Version) Rank(string moniker)
        {
            var tfm = moniker.ToLowerInvariant();
            var dash = tfm.IndexOf('-');
            if (dash >= 0)
            {
                tfm = tfm.Substring(0, dash);
            }

            if (tfm.StartsWith(NetStandardPrefix, StringComparison.Ordinal))
            {
                return (1, ParseDotted(tfm.Substring(NetStandardPrefix.Length)));
            }

            if (tfm.StartsWith(NetCoreAppPrefix, StringComparison.Ordinal))
            {
                return (2, ParseDotted(tfm.Substring(NetCoreAppPrefix.Length)));
            }

            if (tfm.StartsWith(NetPrefix, StringComparison.Ordinal))
            {
                var digits = tfm.Substring(NetPrefix.Length);

                // net5.0 and later always carry a dot; .NET Framework monikers (net48, net472) never do.
                return digits.IndexOf('.') >= 0
                    ? (2, ParseDotted(digits))
                    : (0, ParseUndotted(digits));
            }

            return (-1, new Version(0, 0));
        }

        /// <summary>
        /// Parses <c>10.0</c> into a version, or returns 0.0 when it is not a version.
        /// </summary>
        /// <param name="value">The dotted version text.</param>
        /// <returns>
        /// The version.
        /// </returns>
        private static Version ParseDotted(string value) =>
            Version.TryParse(value.IndexOf('.') >= 0 ? value : value + ".0", out var version) ? version : new Version(0, 0);

        /// <summary>
        /// Parses a .NET Framework version written without dots, such as <c>48</c> or <c>472</c>, into 4.8 or 4.7.2.
        /// </summary>
        /// <param name="value">The digits.</param>
        /// <returns>
        /// The version.
        /// </returns>
        private static Version ParseUndotted(string value) => ParseDotted(string.Join(".", value.ToCharArray()));

        #endregion

    }

}
