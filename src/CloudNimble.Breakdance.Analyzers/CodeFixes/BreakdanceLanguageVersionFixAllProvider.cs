using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Sets <c>LangVersion</c> on every project in the Fix All scope that compiles below Breakdance's minimum, once each.
    /// </summary>
    internal sealed class BreakdanceLanguageVersionFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly BreakdanceLanguageVersionFixAllProvider Instance = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceLanguageVersionFixAllProvider"/> class.
        /// </summary>
        private BreakdanceLanguageVersionFixAllProvider()
        {
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext)
        {
            var projects = fixAllContext.Scope == FixAllScope.Solution
                ? fixAllContext.Solution.Projects
                : [fixAllContext.Project];
            var solution = fixAllContext.Solution;
            foreach (var project in projects)
            {
                if (project.ParseOptions is not CSharpParseOptions parseOptions
                    || parseOptions.LanguageVersion >= BreakdanceLanguageVersionAnalyzer.Minimum)
                {
                    continue;
                }

                solution = solution.WithProjectParseOptions(
                    project.Id,
                    parseOptions.WithLanguageVersion(BreakdanceLanguageVersionAnalyzer.Minimum));
            }

            return Task.FromResult<CodeAction?>(CodeAction.Create(
                BreakdanceLanguageVersionCodeFixProvider.Title,
                _ => Task.FromResult(solution),
                nameof(BreakdanceLanguageVersionCodeFixProvider)));
        }

        #endregion

    }

}
