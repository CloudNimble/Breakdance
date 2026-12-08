using System;
using CloudNimble.Breakdance.Roslyn;

namespace Microsoft.CodeAnalysis.Testing
{

    /// <summary>
    /// Provides extension methods that configure the project a <see cref="SolutionState"/> describes. This class cannot be inherited.
    /// </summary>
    public static class Roslyn_SolutionStateExtensions
    {

        #region Public Methods

        /// <summary>
        /// Gives the analyzers and generators under test an MSBuild property, as a project's <c>CompilerVisibleProperty</c> item does.
        /// </summary>
        /// <param name="state">The test state to configure, such as <c>TestState</c> or <c>FixedState</c>.</param>
        /// <param name="name">The name of the MSBuild property, without the <c>build_property.</c> prefix.</param>
        /// <param name="value">The value of the property. An empty string is allowed.</param>
        /// <returns>
        /// The same <paramref name="state"/>, so calls can be chained.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="state"/> or <paramref name="value"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="name"/> is <see langword="null"/>, empty, or whitespace.
        /// </exception>
        /// <example>
        /// <code>
        /// var test = CreateGeneratorTest&lt;MyGenerator&gt;(source);
        /// test.TestState.AddBuildProperty("RootNamespace", "MyApp").AddBuildProperty("Configuration", "Release");
        /// </code>
        /// </example>
        /// <remarks>
        /// Each property is written to its own global analyzer config file, so a test can add any number of them. The value reaches
        /// the code under test through <c>AnalyzerConfigOptionsProvider.GlobalOptions</c> as <c>build_property.{name}</c>.
        /// </remarks>
        public static SolutionState AddBuildProperty(this SolutionState state, string name, string value)
        {
            ArgumentNullException.ThrowIfNull(state);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(value);

            state.AnalyzerConfigFiles.Add(($"/.breakdance.{name}.globalconfig", $"is_global = true\n{BuildPropertyOptions.BuildPropertyPrefix}{name} = {value}\n"));
            return state;
        }

        #endregion

    }

}
