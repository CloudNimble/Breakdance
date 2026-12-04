using System;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// The test frameworks the Breakdance source generator writes tests for, detected from the compilation's references.
    /// </summary>
    [Flags]
    public enum TestFramework
    {

        /// <summary>
        /// No supported test framework is referenced.
        /// </summary>
        None = 0,

        /// <summary>
        /// MSTest, detected by <c>Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute</c>.
        /// </summary>
        MSTest = 1,

        /// <summary>
        /// NUnit, detected by <c>NUnit.Framework.TestAttribute</c>.
        /// </summary>
        NUnit = 2,

        /// <summary>
        /// TUnit, detected by <c>TUnit.Core.TestAttribute</c>.
        /// </summary>
        TUnit = 4,

        /// <summary>
        /// xUnit v2 or v3, detected by <c>Xunit.FactAttribute</c>.
        /// </summary>
        XUnit = 8,

    }

}
