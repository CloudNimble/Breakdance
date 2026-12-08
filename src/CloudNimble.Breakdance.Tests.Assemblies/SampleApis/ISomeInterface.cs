namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// An interface with a public and a protected method, for the Public API report tests.
    /// </summary>
    public interface ISomeInterface
    {

        #region Public Methods

        /// <summary>
        /// A public method.
        /// </summary>
        void Open();

        /// <summary>
        /// A protected method, which only an interface that extends this one can call.
        /// </summary>
        protected void Guard();

        #endregion

    }

}
