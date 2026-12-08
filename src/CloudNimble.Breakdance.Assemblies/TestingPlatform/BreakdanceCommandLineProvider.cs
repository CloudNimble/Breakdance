using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Provides the <c>--breakdance-generate</c> option, which takes no arguments, to Microsoft.Testing.Platform. This class
    /// cannot be inherited.
    /// </summary>
    internal sealed class BreakdanceCommandLineProvider : ICommandLineOptionsProvider
    {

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

        #region Public Methods

        /// <inheritdoc />
        public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
        [
            new CommandLineOption(
                BreakdanceExtensionInfo.GenerateOptionName,
                "Run every Breakdance baseline generator on this target framework's runtime, then exit without running tests.",
                ArgumentArity.Zero,
                false),
        ];

        /// <inheritdoc />
        public Task<bool> IsEnabledAsync() => Task.FromResult(true);

        /// <inheritdoc />
        public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;

        /// <inheritdoc />
        public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) => ValidationResult.ValidTask;

        #endregion

    }

}
