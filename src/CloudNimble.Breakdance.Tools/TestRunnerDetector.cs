using System;
using System.IO;
using System.Text.Json;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Provides a method that determines whether <c>dotnet test</c> runs in Microsoft.Testing.Platform mode or VSTest mode, the way
    /// the .NET SDK does. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// The logic mirrors <c>TestCommandDefinition.Create</c> in the <see href="https://github.com/dotnet/sdk">.NET SDK</see>
    /// (<c>src/Cli/Microsoft.DotNet.Cli.Definitions/Commands/Test/TestCommandDefinition.cs</c>): the nearest <c>global.json</c>,
    /// searching up from the folder <c>dotnet test</c> runs in, decides through its <c>test.runner</c> value.
    /// </remarks>
    public static class TestRunnerDetector
    {

        #region Fields

        /// <summary>
        /// Specifies the <c>test.runner</c> value that selects Microsoft.Testing.Platform mode.
        /// </summary>
        public const string TestingPlatformRunnerName = "Microsoft.Testing.Platform";

        /// <summary>
        /// Specifies the <c>test.runner</c> value that selects VSTest mode, which is also the mode when no runner is set.
        /// </summary>
        public const string VSTestRunnerName = "VSTest";

        #endregion

        #region Public Methods

        /// <summary>
        /// Determines whether <c>dotnet test</c>, started in the specified folder, runs in Microsoft.Testing.Platform mode.
        /// </summary>
        /// <param name="startDirectory">The folder <c>dotnet test</c> runs in.</param>
        /// <returns>
        /// <see langword="true"/> if the nearest <c>global.json</c> sets <c>test.runner</c> to <see cref="TestingPlatformRunnerName"/>;
        /// <see langword="false"/> if there is no <c>global.json</c>, no runner, or <see cref="VSTestRunnerName"/>.
        /// The runner name is compared without regard to case.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="startDirectory"/> is <see langword="null"/>, empty, or whitespace.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The runner is a value the .NET SDK does not support.
        /// </exception>
        /// <example>
        /// <code>
        /// // global.json: { "test": { "runner": "Microsoft.Testing.Platform" } }
        /// TestRunnerDetector.UsesTestingPlatform("src"); // true
        /// </code>
        /// </example>
        public static bool UsesTestingPlatform(string startDirectory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);

            var globalJsonPath = FindGlobalJson(Path.GetFullPath(startDirectory));
            if (globalJsonPath is null)
            {
                return false;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(globalJsonPath), new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });

            var runner = document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("test", out var test)
                && test.ValueKind == JsonValueKind.Object
                && test.TryGetProperty("runner", out var runnerElement)
                && runnerElement.ValueKind == JsonValueKind.String
                    ? runnerElement.GetString()
                    : null;

            return runner switch
            {
                null => false,
                _ when runner.Equals(VSTestRunnerName, StringComparison.OrdinalIgnoreCase) => false,
                _ when runner.Equals(TestingPlatformRunnerName, StringComparison.OrdinalIgnoreCase) => true,
                _ => throw new InvalidOperationException($"'{globalJsonPath}' sets the test runner to '{runner}', which 'dotnet test' does not support."),
            };
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Finds the nearest <c>global.json</c> in a folder or its parents.
        /// </summary>
        /// <param name="directory">The full path of the folder to start in.</param>
        /// <returns>
        /// The path of the nearest <c>global.json</c>, or <see langword="null"/> when there is none.
        /// </returns>
        private static string FindGlobalJson(string directory)
        {
            for (var current = directory; current is not null; current = Path.GetDirectoryName(current))
            {
                var candidate = Path.Combine(current, "global.json");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        #endregion

    }

}
