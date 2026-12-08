using System;
using System.IO;

namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// A class with a constant of an enum type, for the Public API report tests.
    /// </summary>
    public class SomeEnumFieldClass
    {

        #region Fields

        /// <summary>
        /// An enum constant declared by a type that is not an enum.
        /// </summary>
        public static readonly FileAccess Access = FileAccess.ReadWrite;

        public const DayOfWeek Day = DayOfWeek.Friday;

        #endregion

    }

}
