using Microsoft.AspNetCore.Components.Server.Circuits;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Headless
{

    /// <summary>
    /// Records circuit lifetime and inbound activity on a <see cref="CircuitProbe"/>.
    /// </summary>
    internal sealed class TrackingCircuitHandler : CircuitHandler
    {

        #region Fields

        private readonly CircuitProbe probe;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a handler that writes to <paramref name="probe"/>.
        /// </summary>
        /// <param name="probe">The shared circuit probe.</param>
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
