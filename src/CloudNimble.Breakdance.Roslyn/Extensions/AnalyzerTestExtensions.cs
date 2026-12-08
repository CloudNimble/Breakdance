using System;
using Microsoft.CodeAnalysis.CSharp;

namespace Microsoft.CodeAnalysis.Testing
{

    /// <summary>
    /// Provides extension methods that configure any <see cref="AnalyzerTest{TVerifier}"/>, whatever its verifier.
    /// This class cannot be inherited.
    /// </summary>
    public static class Roslyn_AnalyzerTestExtensions
    {

        #region Public Methods

        /// <summary>
        /// Compiles every C# project in the test with the specified language version.
        /// </summary>
        /// <typeparam name="TVerifier">The type of the test's verifier.</typeparam>
        /// <param name="test">The analyzer, code fix, or generator test to configure.</param>
        /// <param name="languageVersion">One of the enumeration values that specifies the C# version to compile with.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="test"/> is <see langword="null"/>.
        /// </exception>
        /// <example>
        /// <code>
        /// var test = CreateAnalyzerTest&lt;MyAnalyzer&gt;(source, expected);
        /// test.SetLanguageVersion(LanguageVersion.CSharp12);
        /// await test.RunAsync(CurrentTestContext.CancellationToken);
        /// </code>
        /// </example>
        /// <remarks>
        /// The version is applied as a solution transform, after the test has created its projects, so the last call wins.
        /// </remarks>
        public static void SetLanguageVersion<TVerifier>(this AnalyzerTest<TVerifier> test, LanguageVersion languageVersion)
            where TVerifier : IVerifier, new()
        {
            ArgumentNullException.ThrowIfNull(test);

            test.SolutionTransforms.Add((solution, projectId) =>
                solution.GetProject(projectId)?.ParseOptions is CSharpParseOptions options
                    ? solution.WithProjectParseOptions(projectId, options.WithLanguageVersion(languageVersion))
                    : solution);
        }

        #endregion

    }

}
