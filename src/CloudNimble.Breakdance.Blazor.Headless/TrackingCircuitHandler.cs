using Microsoft.AspNetCore.Components.Server.Circuits;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Provides a circuit handler that records circuit openings, closings, and inbound activity on a <see cref="CircuitProbe"/>. This class cannot be inherited.
    /// </summary>
    internal sealed class TrackingCircuitHandler : CircuitHandler
    {

        #region Fields

        private readonly CircuitProbe probe;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="TrackingCircuitHandler"/> class that records on the specified probe.
        /// </summary>
        /// <param name="probe">The circuit probe shared with the test.</param>
        public TrackingCircuitHandler(CircuitProbe probe)
        {
            this.probe = probe;
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
            Func<CircuitInboundActivityContext, Task> next)
        {
            return async context =>
            {
                probe.RecordInbound();
                await next(context).ConfigureAwait(false);
            };
        }

        /// <inheritdoc />
        public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            probe.ClosedIds.Add(circuit.Id);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            probe.OpenedIds.Add(circuit.Id);
            return Task.CompletedTask;
        }

        #endregion

    }

}
