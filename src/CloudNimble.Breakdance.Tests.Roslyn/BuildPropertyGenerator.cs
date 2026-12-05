using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that writes the values of the <c>First</c> and <c>Second</c> MSBuild properties into <c>Values.g.cs</c>.
    /// </summary>
    /// <remarks>
    /// The tests construct it directly, so it has no <c>[Generator]</c> attribute: the attribute only matters to a compiler that
    /// loads generators from an assembly, and here it would raise the analyzer-assembly rules RS1036, RS1038 and RS1041.
    /// </remarks>
    public sealed class BuildPropertyGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// The name of the file the generator adds.
        /// </summary>
        public const string HintName = "Values.g.cs";

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var values = context.AnalyzerConfigOptionsProvider.Select((provider, _) =>
                $"{Read(provider.GlobalOptions, "First")},{Read(provider.GlobalOptions, "Second")}");

            context.RegisterSourceOutput(values, (output, text) => output.AddSource(HintName, Render(text)));
        }

        /// <summary>
        /// Renders the file the generator adds for the given values.
        /// </summary>
        /// <param name="values">The comma-separated property values.</param>
        /// <returns>The generated source.</returns>
        public static string Render(string values)
        {
            return $"public static class Values {{ public const string Text = \"{values}\"; }}";
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Reads one MSBuild property.
        /// </summary>
        /// <param name="options">The global options.</param>
        /// <param name="name">The property's name.</param>
        /// <returns>The value, or <c>missing</c>.</returns>
        private static string Read(Microsoft.CodeAnalysis.Diagnostics.AnalyzerConfigOptions options, string name)
        {
            return options.TryGetValue($"build_property.{name}", out var value) ? value : "missing";
        }

        #endregion

    }

}
