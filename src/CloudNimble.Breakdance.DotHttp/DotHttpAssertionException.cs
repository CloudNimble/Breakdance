using System;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// The exception that is thrown when an HTTP response fails a <see cref="DotHttpAssertions"/> check.
    /// </summary>
    /// <example>
    /// <code>
    /// try
    /// {
    ///     await DotHttpAssertions.AssertValidResponseAsync(response);
    /// }
    /// catch (DotHttpAssertionException ex)
    /// {
    ///     Console.WriteLine($"Assertion failed: {ex.Message}");
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// Every <see cref="DotHttpAssertions"/> method throws this exception rather than a test-framework exception,
    /// so the same assertions work under any test framework.
    /// </remarks>
    public class DotHttpAssertionException : Exception
    {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="DotHttpAssertionException"/> class.
        /// </summary>
        public DotHttpAssertionException()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="DotHttpAssertionException"/> class
        /// with a specified error message.
        /// </summary>
        /// <param name="message">The message that describes the error.</param>
        public DotHttpAssertionException(string message)
            : base(message)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="DotHttpAssertionException"/> class
        /// with a specified error message and inner exception.
        /// </summary>
        /// <param name="message">The message that describes the error.</param>
        /// <param name="innerException">The exception that is the cause of the current exception.</param>
        public DotHttpAssertionException(string message, Exception innerException)
            : base(message, innerException)
        {
        }

        #endregion

    }

}
