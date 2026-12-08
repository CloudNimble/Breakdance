namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// A class whose properties hide one accessor, both accessors, or neither, for the Public API report tests.
    /// </summary>
    public class SomePropertyClass
    {

        #region Properties

        /// <summary>
        /// Gets or sets a value whose accessors are both public.
        /// </summary>
        public int Both { get; set; }

        /// <summary>
        /// Gets a value that only the class can set.
        /// </summary>
        public int ReadOnly { get; private set; }

        /// <summary>
        /// Sets a value that only the class can read.
        /// </summary>
        public int WriteOnly { private get; set; }

        /// <summary>
        /// Gets or sets a value that only the class can use.
        /// </summary>
        private int Hidden { get; set; }

        #endregion

    }

}
