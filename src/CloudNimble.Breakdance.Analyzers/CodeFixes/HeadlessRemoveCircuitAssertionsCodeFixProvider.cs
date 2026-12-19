using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Removes a <c>Circuit</c> assertion from a WebAssembly Headless test (BREAK5105).
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(HeadlessRemoveCircuitAssertionsCodeFixProvider))]
    [Shared]
    public sealed class HeadlessRemoveCircuitAssertionsCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Remove the Circuit assertion";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.HeadlessCircuitOnWebAssembly.Id);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => HeadlessRemoveCircuitAssertionsFixAllProvider.Instance;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            var diagnostic = context.Diagnostics[0];
            if (root?.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
            {
                return;
            }

            var statement = invocation.FirstAncestorOrSelf<StatementSyntax>();
            if (statement is null)
            {
                return;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, cancellationToken => FixAsync(context.Document, statement, cancellationToken), Title),
                diagnostic);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Removes the statement that contains the Circuit assertion.
        /// </summary>
        private static async Task<Document> FixAsync(Document document, StatementSyntax statement, CancellationToken cancellationToken)
        {
            var root = (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            return document.WithSyntaxRoot(root.RemoveNode(statement, SyntaxRemoveOptions.KeepNoTrivia)!);
        }

        #endregion

    }

}
