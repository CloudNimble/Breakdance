using System;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that throws while it produces its output.
    /// </summary>
    public sealed class ThrowingGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// The message of the exception the generator throws.
        /// </summary>
        public const string Message = "The generator failed on purpose.";

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            context.RegisterSourceOutput(context.CompilationProvider, (_, _) => throw new InvalidOperationException(Message));
        }

        #endregion

    }

}
