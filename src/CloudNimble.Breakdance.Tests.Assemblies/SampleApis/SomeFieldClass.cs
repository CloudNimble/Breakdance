using System;

namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// Fields of each visibility, modifier and constant type, for the Public API report tests.
    /// </summary>
    public class SomeFieldClass
    {

        #region Fields

        /// <summary>
        /// A <see cref="bool"/> constant.
        /// </summary>
        public const bool BoolValue = true;

        /// <summary>
        /// A <see cref="byte"/> constant.
        /// </summary>
        public const byte ByteValue = 7;

        /// <summary>
        /// A <see cref="decimal"/> constant, which the compiler writes as a static read-only field.
        /// </summary>
        public const decimal DecimalValue = 1.5m;

        /// <summary>
        /// A <see cref="double"/> constant.
        /// </summary>
        public const double DoubleValue = 1.5;

        public static readonly bool FalseValue = false;

        /// <summary>
        /// A <see cref="float"/> constant.
        /// </summary>
        public const float FloatValue = 2.5f;

        /// <summary>
        /// A static read-only <see cref="Guid"/>.
        /// </summary>
        public static readonly Guid GuidValue = new("0f8fad5b-d9cb-469f-a165-70867728950e");

        /// <summary>
        /// An instance field.
        /// </summary>
        public int InstanceValue;

        /// <summary>
        /// An <see cref="int"/> constant.
        /// </summary>
        public const int IntValue = 3;

        /// <summary>
        /// A <see cref="long"/> constant.
        /// </summary>
        public const long LongValue = 4L;

        /// <summary>
        /// A static field that holds <see langword="null"/>.
        /// </summary>
        public static object NullValue;

        /// <summary>
        /// A read-only instance field.
        /// </summary>
        public readonly int ReadOnlyValue;

        /// <summary>
        /// A <see cref="short"/> constant.
        /// </summary>
        public const short ShortValue = 5;

        public static string StaticValue = "text";

        /// <summary>
        /// A static field whose value cannot be written as text.
        /// </summary>
        public static readonly SomeThrowingValue ThrowingValue = new();

        /// <summary>
        /// A static field whose type has no <c>ToString(IFormatProvider)</c> method.
        /// </summary>
        public static readonly Version VersionValue = new(1, 2, 3);

        /// <summary>
        /// A <c>protected internal</c> instance field.
        /// </summary>
        protected internal int ProtectedInternalValue;

        /// <summary>
        /// A <c>protected</c> instance field.
        /// </summary>
        protected int ProtectedValue;

#pragma warning disable CS0169, CS0649 // The fields exist only to be read through reflection.
        internal int InternalValue;

        private protected int PrivateProtectedValue;

        private int _privateValue;
#pragma warning restore CS0169, CS0649

        #endregion

    }

}
