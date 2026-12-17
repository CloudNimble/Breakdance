using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions.TestHost;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Represents a test host lifetime handler that runs the baseline generators before any test runs, then ends the process
    /// with their result. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// Enabled only when <c>--breakdance-generate</c> is on the command line.
    /// </remarks>
    internal sealed class BreakdanceGenerateLifetime : ITestHostApplicationLifetime
    {

        #region Fields

        /// <summary>
        /// Represents the delegate that runs every baseline generator and returns 0 when all of them succeeded.
        /// </summary>
        private readonly Func<Task<int>> _generateBaselines;

        /// <summary>
        /// Represents the parsed command line.
        /// </summary>
        private readonly ICommandLineOptions _options;

        /// <summary>
        /// Represents whether generated wrapper tests will invoke the generators, so this lifetime must not exit first.
        /// </summary>
        private readonly bool _runWrappers;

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
        /// Initializes a new instance of the <see cref="BreakdanceGenerateLifetime"/> class.
        /// </summary>
        /// <param name="options">The parsed command line.</param>
        /// <param name="generateBaselines">The delegate that runs every baseline generator and returns 0 when all of them succeeded.</param>
        public BreakdanceGenerateLifetime(ICommandLineOptions options, Func<Task<int>> generateBaselines)
            : this(options, generateBaselines, runWrappers: false)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceGenerateLifetime"/> class.
        /// </summary>
        /// <param name="options">The parsed command line.</param>
        /// <param name="generateBaselines">The delegate that runs every baseline generator and returns 0 when all of them succeeded.</param>
        /// <param name="runWrappers"><see langword="true"/> if generated wrapper tests will invoke the generators.</param>
        public BreakdanceGenerateLifetime(ICommandLineOptions options, Func<Task<int>> generateBaselines, bool runWrappers)
        {
            _options = options;
            _generateBaselines = generateBaselines;
            _runWrappers = runWrappers;
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public Task AfterRunAsync(int exitCode, CancellationToken cancellation) => Task.CompletedTask;

        /// <summary>
        /// Asynchronously runs the baseline generators and exits the process with their result, so no tests run.
        /// </summary>
        /// <param name="cancellationToken">The token to monitor for cancellation requests. It is not used; generation runs to completion.</param>
        /// <returns>
        /// A task that never completes normally, because the process exits.
        /// </returns>
        public async Task BeforeRunAsync(CancellationToken cancellationToken) => Exit(await _generateBaselines().ConfigureAwait(false));

        /// <inheritdoc />
        public Task<bool> IsEnabledAsync() =>
            Task.FromResult(!_runWrappers && _options.IsOptionSet(BreakdanceExtensionInfo.GenerateOptionName));

        #endregion

        #region Private Methods

        /// <summary>
        /// Ends the process with the specified exit code.
        /// </summary>
        /// <param name="exitCode">The exit code of the process: 0 when every baseline generator succeeded.</param>
        /// <remarks>
        /// Excluded from code coverage because a test that reaches it ends the test run.
        /// </remarks>
        [ExcludeFromCodeCoverage]
        private static void Exit(int exitCode) => Environment.Exit(exitCode);

        #endregion

    }

}
