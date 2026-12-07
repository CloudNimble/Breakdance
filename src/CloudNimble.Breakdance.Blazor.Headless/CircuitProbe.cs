using System.Collections.Concurrent;
using System.Threading;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Counts Interactive Server circuit open/close and inbound hub activity.
    /// </summary>
    public sealed class CircuitProbe
    {

        #region Fields

        private int inboundActivities;

        #endregion

        #region Properties

        /// <summary>
        /// Circuit ids that have closed.
        /// </summary>
        public ConcurrentBag<string> ClosedIds { get; } = [];

        /// <summary>
        /// Inbound circuit activity (JS interop completions and UI events).
        /// </summary>
        public int InboundActivities => Volatile.Read(ref inboundActivities);

        /// <summary>
        /// Circuit ids that have opened.
        /// </summary>
        public ConcurrentBag<string> OpenedIds { get; } = [];

        #endregion

        #region Public Methods

        /// <summary>
        /// Records one inbound hub activity.
        /// </summary>
        public void RecordInbound() => Interlocked.Increment(ref inboundActivities);

        /// <summary>
        /// A snapshot of opened/closed ids and inbound count.
        /// </summary>
        /// <returns>The current circuit snapshot.</returns>
        public CircuitSnapshot Snapshot() =>
            new(OpenedIds.ToArray(), ClosedIds.ToArray(), InboundActivities);

        #endregion

    }

}
