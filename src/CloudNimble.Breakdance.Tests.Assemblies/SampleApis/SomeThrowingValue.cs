using System;

namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// A value that cannot be written as text, for the Public API report tests.
    /// </summary>
    public class SomeThrowingValue
    {

        #region Public Methods

        /// <summary>
        /// Always fails.
        /// </summary>
        /// <returns>Nothing.</returns>
        /// <exception cref="InvalidOperationException">Always.</exception>
        public override string ToString() => throw new InvalidOperationException("This value has no text.");

        #endregion

    }

}
