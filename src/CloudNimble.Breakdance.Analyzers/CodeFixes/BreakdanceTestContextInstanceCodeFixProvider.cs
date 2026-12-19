using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Rewrites <c>TestContext.Member</c>, where <c>TestContext</c> is MSTest's type, to <c>CurrentTestContext.Member</c> (BREAK5401).
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceTestContextInstanceCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceTestContextInstanceCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Use CurrentTestContext";

        /// <summary>
        /// MSTest's context type.
        /// </summary>
        internal const string TestContextTypeName = "Microsoft.VisualStudio.TestTools.UnitTesting.TestContext";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.TestContextInstanceAccess.Id);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => BreakdanceTestContextInstanceFixAllProvider.Instance;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root?.FindNode(context.Span, getInnermostNodeForTie: true) is not MemberAccessExpressionSyntax access)
            {
                return;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, cancellationToken => ReplaceAsync(context.Document, [access.Expression.Span], cancellationToken), Title),
                context.Diagnostics);
        }

        /// <summary>
        /// Replaces each type-name receiver at <paramref name="spans"/> with <c>CurrentTestContext</c>.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="spans">The receiver spans.</param>
        /// <param name="cancellationToken">A token that cancels the fix.</param>
        /// <returns>The changed solution.</returns>
        internal static async Task<Solution> ReplaceAsync(
            Document document,
            IReadOnlyCollection<Microsoft.CodeAnalysis.Text.TextSpan> spans,
            CancellationToken cancellationToken)
        {
            if (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } root)
            {
                return document.Project.Solution;
            }

            var receivers = root.DescendantNodes().OfType<ExpressionSyntax>()
                .Where(expression => spans.Contains(expression.Span) && expression.Parent is MemberAccessExpressionSyntax access && access.Expression == expression)
                .ToList();
            if (receivers.Count == 0)
            {
                return document.Project.Solution;
            }

            root = root.ReplaceNodes(receivers, (original, _) =>
                SyntaxFactory.IdentifierName(BreakdanceTestContextGenerator.PropertyName).WithTriviaFrom(original));
            return document.WithSyntaxRoot(root).Project.Solution;
        }

        #endregion

    }

}
