using System.Collections.Generic;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// The files an upgrade changed.
    /// </summary>
    /// <param name="ChangedCode">Whether a code fix wrote a file.</param>
    /// <param name="PackageFiles">The MSBuild files whose package reference was replaced.</param>
    public readonly struct UpgradeResult(bool ChangedCode, IReadOnlyList<string> PackageFiles)
    {

        #region Properties

        /// <summary>
        /// Gets a value indicating whether a code fix wrote a source file, a project file, or both.
        /// </summary>
        /// <value>
        /// <see langword="true"/> when <c>dotnet breakdance upgrade</c> applied a Breakdance code fix; otherwise, <see langword="false"/>.
        /// </value>
        public bool ChangedCode { get; } = ChangedCode;

        /// <summary>
        /// Gets the MSBuild files in which <see cref="PackageUpgrader.LegacyPackageId"/> was replaced.
        /// </summary>
        /// <value>
        /// The paths. Empty when no file named that package.
        /// </value>
        public IReadOnlyList<string> PackageFiles { get; } = PackageFiles;

        #endregion

    }

}
