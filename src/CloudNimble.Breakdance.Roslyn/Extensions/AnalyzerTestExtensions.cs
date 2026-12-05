using System;
using Microsoft.CodeAnalysis.CSharp;

namespace Microsoft.CodeAnalysis.Testing
{

    /// <summary>
    /// Extension methods that configure any <see cref="AnalyzerTest{TVerifier}"/>, whatever its verifier.
    /// </summary>
    public static class Roslyn_AnalyzerTestExtensions
    {

        #region Public Methods

        /// <summary>
        /// Compiles every C# project in the test with the given language version.
        /// </summary>
        /// <typeparam name="TVerifier">The test's verifier.</typeparam>
        /// <param name="test">The analyzer, code fix or generator test.</param>
        /// <param name="languageVersion">The C# version to compile with.</param>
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
