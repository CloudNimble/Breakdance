using Microsoft.Build.Locator;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Registers the machine's MSBuild before any MSBuild type is used. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// <see cref="MSBuildLocator.RegisterDefaults"/> has to run before the workspace assembly loads
    /// <c>Microsoft.Build</c>, so this type references the locator and nothing from the workspace.
    /// </remarks>
    internal static class MsBuildRegistration
    {

        #region Fields

        private static bool _registered;

        #endregion

        #region Public Methods

        /// <summary>
        /// Registers the highest installed MSBuild, once.
        /// </summary>
        /// <exception cref="System.InvalidOperationException">
        /// No Visual Studio or .NET SDK MSBuild could be found, or MSBuild was already loaded.
        /// </exception>
        public static void Register()
        {
            if (_registered || MSBuildLocator.IsRegistered)
            {
                _registered = true;
                return;
            }

            MSBuildLocator.RegisterDefaults();
            _registered = true;
        }

        #endregion

    }

}
