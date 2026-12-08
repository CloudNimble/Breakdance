#if !NET5_0_OR_GREATER
namespace System
{

    /// <summary>
    /// Marks a program element as obsolete, with the <see cref="DiagnosticId"/> that .NET 5 added. This class cannot be
    /// inherited.
    /// </summary>
    /// <remarks>
    /// The compiler recognizes an obsolete attribute by its full name, so on .NET Framework and .NET Standard this copy
    /// replaces the one in mscorlib inside this assembly. Consumers on those platforms then see the same diagnostic id, such
    /// as BREAK7000, as consumers on modern .NET instead of CS0618. The project suppresses the CS0436 warning this causes.
    /// Only the members this assembly uses are declared; the compiler reads the error flag from the constructor's
    /// <see cref="bool"/> argument, as it does for mscorlib's attribute.
    /// </remarks>
    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Constructor | AttributeTargets.Method
        | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Interface | AttributeTargets.Delegate,
        Inherited = false)]
    internal sealed class ObsoleteAttribute : Attribute
    {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="ObsoleteAttribute"/> class that reports a warning.
        /// </summary>
        /// <param name="message">The message that says what to use instead.</param>
        public ObsoleteAttribute(string message)
            : this(message, false)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ObsoleteAttribute"/> class.
        /// </summary>
        /// <param name="message">The message that says what to use instead.</param>
        /// <param name="error"><see langword="true"/> to make a use of the element an error; <see langword="false"/> to make it a warning.</param>
        public ObsoleteAttribute(string message, bool error)
        {
            Message = message;
            IsError = error;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the id the compiler reports a use of the element with, instead of CS0618.
        /// </summary>
        /// <value>
        /// The diagnostic id, such as <c>BREAK7000</c>, or <see langword="null"/> to report CS0618.
        /// </value>
        public string DiagnosticId { get; set; }

        /// <summary>
        /// Gets a value that indicates whether a use of the element is an error.
        /// </summary>
        /// <value>
        /// <see langword="true"/> if a use is an error; <see langword="false"/> if it is a warning.
        /// </value>
        public bool IsError { get; }

        /// <summary>
        /// Gets the message that says what to use instead.
        /// </summary>
        /// <value>
        /// The message passed to the constructor.
        /// </value>
        public string Message { get; }

        #endregion

    }

}
#endif
