using System;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Assemblies;
using Microsoft.Testing.Platform.Services;

namespace Microsoft.Testing.Platform.Builder
{

    /// <summary>
    /// Provides methods that register Breakdance baseline generation with Microsoft.Testing.Platform. This class cannot be
    /// inherited.
    /// </summary>
    public static class BreakdanceTestingPlatformExtensions
    {

        #region Public Methods

        /// <summary>
        /// Adds the <c>--breakdance-generate</c> option. When it is set, the test application runs the baseline generators and
        /// exits with their result instead of running tests.
        /// </summary>
        /// <param name="builder">The test application builder.</param>
        /// <param name="generateBaselines">The delegate that runs every baseline generator and returns 0 when all of them succeeded.</param>
        /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="generateBaselines"/> is <see langword="null"/>.</exception>
        /// <example>
        /// The Breakdance source generator emits the call from the project's <c>TestingPlatformBuilderHook</c>:
        /// <code>
        /// builder.AddBreakdance(BreakdanceBaselines.GenerateBaselinesAsync);
        /// </code>
        /// </example>
        /// <remarks>
        /// A project with its own Main receives this only if that Main calls <c>AddSelfRegisteredExtensions</c>.
        /// </remarks>
        public static void AddBreakdance(this ITestApplicationBuilder builder, Func<Task<int>> generateBaselines)
        {
            Ensure.ArgumentNotNull(builder, nameof(builder));
            Ensure.ArgumentNotNull(generateBaselines, nameof(generateBaselines));

            builder.CommandLine.AddProvider(() => new BreakdanceCommandLineProvider());
            builder.TestHost.AddTestHostApplicationLifetime(serviceProvider => new BreakdanceGenerateLifetime(serviceProvider.GetCommandLineOptions(), generateBaselines));
        }

        #endregion

    }

}
