using CloudNimble.Breakdance.Assemblies;

namespace CloudNimble.Breakdance.Tests.Assemblies.Fixtures
{

    /// <summary>
    /// Represents a <see cref="BreakdanceTestBase"/> whose derived class releases only unmanaged resources, the way a finalizer
    /// would.
    /// </summary>
    public class UnmanagedOnlyTestBase : BreakdanceTestBase
    {

        #region Public Methods

        /// <summary>
        /// Calls the protected <see cref="BreakdanceTestBase.Dispose(bool)"/> method without releasing managed resources.
        /// </summary>
        public void ReleaseUnmanagedResources()
        {
            Dispose(disposing: false);
        }

        #endregion

    }

}
