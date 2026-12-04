using System;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.MSTest
{

    /// <summary>
    /// Holds tests until all of them are running at once, so a test that passes proves the tests overlapped.
    /// </summary>
    public static class ParallelBarrier
    {

        #region Fields

        /// <summary>
        /// The number of tests that wait at the barrier.
        /// </summary>
        /// <remarks>
        /// Two, so the tests overlap even on a build agent with two cores.
        /// </remarks>
        public const int Participants = 2;

        /// <summary>
        /// Completes when the last participant arrives.
        /// </summary>
        private static readonly TaskCompletionSource<bool> AllArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// How many participants have arrived.
        /// </summary>
        private static int _arrived;

        #endregion

        #region Public Methods

        /// <summary>
        /// Waits until every participant has arrived.
        /// </summary>
        /// <returns>A task that completes when every participant has arrived.</returns>
        /// <exception cref="TimeoutException">The other participants did not arrive within 30 seconds, so the tests did not run at once.</exception>
        public static async Task ArriveAndWaitAsync()
        {
            if (Interlocked.Increment(ref _arrived) == Participants)
            {
                AllArrived.TrySetResult(true);
            }

            var first = await Task.WhenAny(AllArrived.Task, Task.Delay(TimeSpan.FromSeconds(30))).ConfigureAwait(false);
            if (first != AllArrived.Task)
            {
                throw new TimeoutException("The parallel tests did not run at the same time.");
            }
        }

        #endregion

    }

}
