using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Moves every direct <c>BreakdanceMSTestBase</c> subclass in the scope in one rewrite per project.
    /// </summary>
    /// <remarks>
    /// One fix at a time drops the legacy <c>using</c> after the first class, and the next class no longer binds.
    /// <c>BatchFixer</c> then merges two edits of the same file and keeps one of them.
    /// </remarks>
    internal sealed class BreakdanceMSTestBaseFixAllProvider : FixAllProvider
    {

        #region Fields

        /// <summary>
        /// The one instance of the provider.
        /// </summary>
        public static readonly BreakdanceMSTestBaseFixAllProvider Instance = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdanceMSTestBaseFixAllProvider"/> class.
        /// </summary>
        private BreakdanceMSTestBaseFixAllProvider()
        {
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override async Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext)
        {
            var projects = fixAllContext.Scope == FixAllScope.Solution
                ? fixAllContext.Solution.Projects
                : [fixAllContext.Project];
            var solution = fixAllContext.Solution;
            foreach (var project in projects)
            {
                var current = solution.GetProject(project.Id);
                if (current is null)
                {
                    continue;
                }

                var bases = await BasesInScopeAsync(fixAllContext, current).ConfigureAwait(false);
                if (bases.Count == 0)
                {
                    continue;
                }

                solution = await BreakdanceMSTestBaseCodeFixProvider.FixAsync(current, bases, fixAllContext.CancellationToken)
                    .ConfigureAwait(false);
            }

            return CodeAction.Create(
                BreakdanceMSTestBaseCodeFixProvider.Title,
                _ => Task.FromResult(solution),
                BreakdanceMSTestBaseCodeFixProvider.Title);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// The base-list entries in <paramref name="project"/> that this Fix All scope includes.
        /// </summary>
        /// <param name="fixAllContext">The Fix All context.</param>
        /// <param name="project">The project to read.</param>
        /// <returns>The entries, by document and span.</returns>
        private static async Task<List<(DocumentId DocumentId, Microsoft.CodeAnalysis.Text.TextSpan Span)>> BasesInScopeAsync(
            FixAllContext fixAllContext,
            Project project)
        {
            var bases = new List<(DocumentId, Microsoft.CodeAnalysis.Text.TextSpan)>();
            foreach (var document in project.Documents)
            {
                if (fixAllContext.Scope == FixAllScope.Document && document.Id != fixAllContext.Document?.Id)
                {
                    continue;
                }

                if (await document.GetSyntaxRootAsync(fixAllContext.CancellationToken).ConfigureAwait(false) is not { } root
                    || await document.GetSemanticModelAsync(fixAllContext.CancellationToken).ConfigureAwait(false) is not { } model)
                {
                    continue;
                }

                var legacy = model.Compilation.GetTypeByMetadataName("CloudNimble.Breakdance.Extensions.MSTest2.BreakdanceMSTestBase");
                if (legacy is null)
                {
                    continue;
                }

                bases.AddRange(root.DescendantNodes().OfType<TypeSyntax>()
                    .Where(type => type.Parent is SimpleBaseTypeSyntax
                        && SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(type, fixAllContext.CancellationToken).Type, legacy))
                    .Select(type => (document.Id, type.Span)));
            }

            return bases;
        }

        #endregion

    }

}
