using System.Collections.Concurrent;
using System.Threading;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Provides thread-safe counters for Interactive Server circuit openings, closings, and inbound hub activity. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// For assertions, prefer <see cref="BlazorHeadlessBreakdanceTestBase.Circuit"/>, which reads these counters.
    /// </remarks>
    public sealed class CircuitProbe
    {

        #region Fields

        private int inboundActivities;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the ids of the circuits that have closed.
        /// </summary>
        /// <value>
        /// A thread-safe collection of circuit ids.
        /// </value>
        public ConcurrentBag<string> ClosedIds { get; } = [];

        /// <summary>
        /// Gets the number of inbound circuit activities, such as JavaScript interop completions and UI events.
        /// </summary>
        /// <value>
        /// The number of inbound activities recorded so far.
        /// </value>
        public int InboundActivities => Volatile.Read(ref inboundActivities);

        /// <summary>
        /// Gets the ids of the circuits that have opened.
        /// </summary>
        /// <value>
        /// A thread-safe collection of circuit ids.
        /// </value>
        public ConcurrentBag<string> OpenedIds { get; } = [];

        #endregion

        #region Public Methods

        /// <summary>
        /// Records one inbound hub activity.
        /// </summary>
        public void RecordInbound() => Interlocked.Increment(ref inboundActivities);

        /// <summary>
        /// Captures the current circuit ids and inbound activity count.
        /// </summary>
        /// <returns>
        /// A snapshot that does not change as more activity is recorded.
        /// </returns>
        public CircuitSnapshot Snapshot() =>
            new(OpenedIds.ToArray(), ClosedIds.ToArray(), InboundActivities);

        #endregion

    }

}
