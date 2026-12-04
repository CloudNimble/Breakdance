using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions.TestHost;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Runs the baseline generators before any test runs, then ends the process with their result.
    /// </summary>
    /// <remarks>
    /// Enabled only when <c>--breakdance-generate</c> is on the command line.
    /// </remarks>
    internal sealed class BreakdanceGenerateLifetime : ITestHostApplicationLifetime
    {

        #region Fields

        /// <summary>
        /// Runs every baseline generator and returns 0 when all of them succeeded.
        /// </summary>
        private readonly Func<Task<int>> _generateBaselines;

        /// <summary>
        /// The parsed command line.
        /// </summary>
        private readonly ICommandLineOptions _options;

        #endregion

        #region Properties

        /// <inheritdoc />
        public string Description => BreakdanceExtensionInfo.Description;

        /// <inheritdoc />
        public string DisplayName => BreakdanceExtensionInfo.DisplayName;

        /// <inheritdoc />
        public string Uid => BreakdanceExtensionInfo.Uid;

        /// <inheritdoc />
        public string Version => BreakdanceExtensionInfo.Version;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates the lifetime handler.
        /// </summary>
        /// <param name="options">The parsed command line.</param>
        /// <param name="generateBaselines">Runs every baseline generator and returns 0 when all of them succeeded.</param>
        public BreakdanceGenerateLifetime(ICommandLineOptions options, Func<Task<int>> generateBaselines)
        {
            _options = options;
            _generateBaselines = generateBaselines;
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public Task AfterRunAsync(int exitCode, CancellationToken cancellation) => Task.CompletedTask;

        /// <summary>
        /// Runs the baseline generators and exits the process with their result, so no tests run.
        /// </summary>
        /// <param name="cancellationToken">Not used; generation runs to completion.</param>
        /// <returns>A task that never completes normally, because the process exits.</returns>
        public async Task BeforeRunAsync(CancellationToken cancellationToken)
        {
            var exitCode = await _generateBaselines().ConfigureAwait(false);
            Environment.Exit(exitCode);
        }

        /// <inheritdoc />
        public Task<bool> IsEnabledAsync() => Task.FromResult(_options.IsOptionSet(BreakdanceExtensionInfo.GenerateOptionName));

        #endregion

    }

}
