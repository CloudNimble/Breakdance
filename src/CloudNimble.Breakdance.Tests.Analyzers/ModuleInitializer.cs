using System.Runtime.CompilerServices;
using CloudNimble.EasyAF.MSBuild;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Registers MSBuild when the test assembly loads.
    /// </summary>
    /// <remarks>
    /// This runs before test discovery, so MSBuildLocator can redirect assembly resolution to the SDK before any MSBuild
    /// types are loaded.
    /// </remarks>
    internal static class ModuleInitializer
    {

        #region Public Methods

        /// <summary>
        /// Registers MSBuild when the assembly is loaded, before test discovery.
        /// </summary>
        [ModuleInitializer]
        internal static void Initialize()
        {
            MSBuildProjectManager.EnsureMSBuildRegistered();
        }

        #endregion

    }

}
