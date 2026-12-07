using System;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Provides fluent assertions over Interactive Server circuit activity. This class cannot be inherited.
    /// </summary>
    /// <example>
    /// <code>
    /// var before = CircuitProbe.InboundActivities;
    /// await ClickAsync("#increment");
    /// Circuit.ShouldHaveOpened().ShouldHaveHandledEvents(before);
    /// </code>
    /// </example>
    public sealed class CircuitAssertions
    {

        #region Fields

        private readonly CircuitProbe probe;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="CircuitAssertions"/> class over the specified probe.
        /// </summary>
        /// <param name="probe">The circuit probe whose counters the assertions read.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="probe"/> is <see langword="null"/>.
        /// </exception>
        public CircuitAssertions(CircuitProbe probe)
        {
            ArgumentNullException.ThrowIfNull(probe);
            this.probe = probe;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Asserts that inbound hub activity has grown by at least <paramref name="atLeast"/> since the count was <paramref name="previousInbound"/>.
        /// </summary>
        /// <param name="previousInbound">The value of <see cref="CircuitProbe.InboundActivities"/> before the action under test.</param>
        /// <param name="atLeast">The minimum number of new inbound activities. The default is 1.</param>
        /// <returns>
        /// This instance, so further assertions can be chained.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="previousInbound"/> or <paramref name="atLeast"/> is negative.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Fewer than <paramref name="atLeast"/> inbound activities have been recorded since <paramref name="previousInbound"/>.
        /// </exception>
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
        /// Asserts that circuits have handled at least <paramref name="atLeast"/> inbound hub activities in total.
        /// </summary>
        /// <param name="atLeast">The minimum total number of inbound activities. The default is 1.</param>
        /// <returns>
        /// This instance, so further assertions can be chained.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="atLeast"/> is negative.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Fewer than <paramref name="atLeast"/> inbound activities have been recorded.
        /// </exception>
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
        /// <returns>
        /// This instance, so further assertions can be chained.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// No circuit has opened.
        /// </exception>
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
