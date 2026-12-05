using System;
using System.Diagnostics;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that keeps busy for a set time before it writes its output, checking its cancellation token or ignoring it.
    /// </summary>
    public sealed class SpinningGenerator : IIncrementalGenerator
    {

        #region Fields

        private readonly bool _checksCancellation;
        private readonly TimeSpan _duration;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates the generator.
        /// </summary>
        /// <param name="duration">How long each run keeps busy.</param>
        /// <param name="checksCancellation">Whether it checks its cancellation token while it is busy.</param>
        public SpinningGenerator(TimeSpan duration, bool checksCancellation)
        {
            _duration = duration;
            _checksCancellation = checksCancellation;
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            context.RegisterSourceOutput(context.CompilationProvider, (output, _) =>
            {
                var busy = Stopwatch.StartNew();
                while (busy.Elapsed < _duration)
                {
                    if (_checksCancellation)
                    {
                        output.CancellationToken.ThrowIfCancellationRequested();
                    }
                }

                output.AddSource("Spun.g.cs", "// done");
            });
        }

        #endregion

    }

}
