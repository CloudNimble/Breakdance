namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// A class with overloaded indexers, for the Public API report tests.
    /// </summary>
    public class SomeIndexerClass
    {

        #region Properties

        /// <summary>
        /// Gets or sets the value at an index.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>The index.</returns>
        public int this[int index]
        {
            get => index;
            set { }
        }

        /// <summary>
        /// Gets the value for a key.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The key.</returns>
        public string this[string key] => key;

        /// <summary>
        /// Gets the value for a key and an index.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="index">The index.</param>
        /// <returns>The key.</returns>
        public string this[string key, int index] => key;

        #endregion

    }

}
