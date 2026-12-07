using System;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Fluent checks for Interactive Server circuit activity.
    /// </summary>
    public sealed class CircuitAssertions
    {

        #region Fields

        private readonly CircuitProbe probe;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates assertions over <paramref name="probe"/>.
        /// </summary>
        /// <param name="probe">The circuit probe.</param>
        public CircuitAssertions(CircuitProbe probe)
        {
            ArgumentNullException.ThrowIfNull(probe);
            this.probe = probe;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Asserts that inbound hub activity increased by at least <paramref name="atLeast"/> since
        /// <paramref name="previousInbound"/>.
        /// </summary>
        /// <param name="previousInbound">The inbound count before the action under test.</param>
        /// <param name="atLeast">Minimum number of new inbound activities.</param>
        /// <returns>This instance.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="previousInbound"/> or <paramref name="atLeast"/> is negative.</exception>
        public CircuitAssertions ShouldHaveHandledEvents(int previousInbound, int atLeast = 1)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(previousInbound);
            ArgumentOutOfRangeException.ThrowIfNegative(atLeast);
            var actual = probe.InboundActivities - previousInbound;
            if (actual < atLeast)
            {
                throw new InvalidOperationException(
                    $"Expected at least {atLeast} inbound circuit event(s) since {previousInbound}, observed {actual} (total {probe.InboundActivities}).");
            }

            return this;
        }

        /// <summary>
        /// Asserts that the circuit has handled at least <paramref name="atLeast"/> inbound hub activities.
        /// </summary>
        /// <param name="atLeast">Minimum inbound count.</param>
        /// <returns>This instance.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="atLeast"/> is negative.</exception>
        public CircuitAssertions ShouldHaveHandledEvents(int atLeast = 1)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(atLeast);
            if (probe.InboundActivities < atLeast)
            {
                throw new InvalidOperationException(
                    $"Expected at least {atLeast} inbound circuit event(s), observed {probe.InboundActivities}.");
            }

            return this;
        }

        /// <summary>
        /// Asserts that at least one Interactive Server circuit has opened.
        /// </summary>
        /// <returns>This instance.</returns>
        public CircuitAssertions ShouldHaveOpened()
        {
            if (probe.OpenedIds.IsEmpty)
            {
                throw new InvalidOperationException("Expected an Interactive Server circuit to have opened.");
            }

            return this;
        }

        #endregion

    }

}
