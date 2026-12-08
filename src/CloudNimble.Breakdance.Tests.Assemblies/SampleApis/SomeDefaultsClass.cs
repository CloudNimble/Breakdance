using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// Methods whose optional parameters have unusual default values, for the Public API report tests.
    /// </summary>
    public class SomeDefaultsClass
    {

        #region Public Methods

        /// <summary>
        /// A method whose <see cref="bool"/> parameter defaults to <see langword="false"/>.
        /// </summary>
        /// <param name="flag">An optional bool.</param>
        public void FalseDefault(bool flag = false)
        {
        }

        /// <summary>
        /// A method whose parameter is marked optional without a default value, as COM interop signatures are.
        /// </summary>
        /// <param name="value">An optional object.</param>
        public void OptionalWithoutADefault([Optional] object value)
        {
        }

        /// <summary>
        /// A method whose optional parameter defaults to a null <c>IUnknown</c>, as COM interop signatures do.
        /// </summary>
        /// <param name="value">An optional object.</param>
        public void UnknownConstant([Optional, IUnknownConstant] object value)
        {
        }

        /// <summary>
        /// A method whose enum default value is not a named member of the enum.
        /// </summary>
        /// <param name="day">An optional enum.</param>
        public void UnnamedEnumValue(DayOfWeek day = (DayOfWeek)42)
        {
        }

        #endregion

    }

}
