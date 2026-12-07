using System;
using System.Diagnostics;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Provides argument checks that work on every target framework. This class cannot be inherited.
    /// </summary>
    internal static class Ensure
    {

        /// <summary>
        /// Throws an exception when the specified argument is <see langword="null"/>.
        /// </summary>
        /// <param name="argument">The argument to check.</param>
        /// <param name="argumentName">The name of the parameter that <paramref name="argument"/> was passed to.</param>
        /// <exception cref="ArgumentNullException"><paramref name="argument"/> is <see langword="null"/>.</exception>
        [DebuggerStepThrough]
        public static void ArgumentNotNull(object argument, string argumentName)
        {

#if NET10_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(argument, argumentName);
#else
            if (argument is null)
            {
                throw new ArgumentNullException(argumentName);
            }
#endif

        }

        /// <summary>
        /// Throws an exception when the specified string argument is <see langword="null"/>, empty, or only white space.
        /// </summary>
        /// <param name="argument">The argument to check.</param>
        /// <param name="argumentName">The name of the parameter that <paramref name="argument"/> was passed to.</param>
        /// <exception cref="ArgumentException"><paramref name="argument"/> is <see langword="null"/>, empty, or only white space.</exception>
        [DebuggerStepThrough]
        public static void ArgumentNotNullOrWhiteSpace(string argument, string argumentName)
        {

#if NET10_0_OR_GREATER
            ArgumentException.ThrowIfNullOrWhiteSpace(argument, argumentName);
#else
            if (string.IsNullOrWhiteSpace(argument))
            {
                throw new ArgumentException("The value cannot be null, empty, or whitespace.", argumentName);
            }
#endif

        }
    }

}
