using System;

namespace CloudNimble.Breakdance.Tests.Assemblies.Fixtures
{

    /// <summary>
    /// Represents a service that records whether the dependency injection container that created it has disposed it.
    /// </summary>
    public class DisposalTrackingService : IDisposable
    {

        #region Properties

        /// <summary>
        /// Gets a value that indicates whether <see cref="Dispose"/> has been called.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if the service has been disposed; otherwise, <see langword="false"/>.
        /// </value>
        public bool IsDisposed { get; private set; }

        #endregion

        #region Public Methods

        /// <summary>
        /// Records that the service has been disposed.
        /// </summary>
        public void Dispose()
        {
            IsDisposed = true;
            GC.SuppressFinalize(this);
        }

        #endregion

    }

}
