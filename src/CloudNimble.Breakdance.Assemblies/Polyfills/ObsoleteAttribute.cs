#if !NET5_0_OR_GREATER
namespace System
{

    /// <summary>
    /// Marks a program element as obsolete, with the <see cref="DiagnosticId"/> that .NET 5 added.
    /// </summary>
    /// <remarks>
    /// The compiler recognizes an obsolete attribute by its full name, so on .NET Framework and .NET Standard this copy
    /// replaces the one in mscorlib inside this assembly. Consumers on those platforms then see the same diagnostic id, such
    /// as BREAK7000, as consumers on modern .NET instead of CS0618. The project suppresses the CS0436 warning this causes.
    /// Only the members this assembly uses are declared.
    /// </remarks>
    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Constructor | AttributeTargets.Method
        | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Interface | AttributeTargets.Delegate,
        Inherited = false)]
    internal sealed class ObsoleteAttribute(string message) : Attribute
    {

        #region Properties

        /// <summary>
        /// Gets or sets the id the compiler reports a use of the element with, instead of CS0618.
        /// </summary>
        public string DiagnosticId { get; set; }

        /// <summary>
        /// Gets the message that says what to use instead.
        /// </summary>
        public string Message { get; } = message;

        #endregion

    }

}
#endif
