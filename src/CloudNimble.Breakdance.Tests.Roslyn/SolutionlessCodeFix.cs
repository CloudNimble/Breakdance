using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Renames a call to <c>Old</c> with <see cref="SolutionlessCodeAction"/>.
    /// </summary>
    internal sealed class SolutionlessCodeFix : CodeFixProvider
    {

        #region Fields

        private const string DiagnosticId = "BDHOST0002";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds => [DiagnosticId];

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider()
        {
            return WellKnownFixAllProviders.BatchFixer;
        }

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root is null)
            {
                return;
            }

            var token = root.FindNode(context.Span).DescendantTokens().FirstOrDefault(candidate => candidate.Text == "Old");
            if (token.Text != "Old")
            {
                return;
            }

            var renamed = SyntaxFactory.Identifier(token.LeadingTrivia, "New", token.TrailingTrivia);
            var changed = context.Document.WithSyntaxRoot(root.ReplaceToken(token, renamed));
            var solution = changed.Project.Solution;
            context.RegisterCodeFix(new SolutionlessCodeAction(solution), context.Diagnostics);
        }

        #endregion

    }

}
