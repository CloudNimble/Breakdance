using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Renames a call to <c>Old</c> with <see cref="WellKnownFixAllProviders.BatchFixer"/>.
    /// </summary>
    /// <remarks>
    /// <c>BDHOST0001</c> is a compiler id. Batch Fixer fixes it when the test supplies compiler diagnostics, and changes
    /// nothing when Fix All sees only analyzer diagnostics.
    /// </remarks>
    internal sealed class CompilerIdBatchCodeFix : CodeFixProvider
    {

        #region Fields

        private const string DiagnosticId = "BDHOST0001";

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

            context.RegisterCodeFix(
                CodeAction.Create(
                    "Use New",
                    cancellationToken => RenameAsync(context.Document, token, cancellationToken),
                    nameof(CompilerIdBatchCodeFix)),
                context.Diagnostics);
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Replaces <paramref name="token"/> with <c>New</c>.
        /// </summary>
        /// <param name="document">The document that contains the call.</param>
        /// <param name="token">The <c>Old</c> identifier.</param>
        /// <param name="cancellationToken">A token that cancels the edit.</param>
        /// <returns>The document with the call renamed.</returns>
        internal static async Task<Document> RenameAsync(Document document, SyntaxToken token, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(document);

            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            if (root is null)
            {
                return document;
            }

            var renamed = SyntaxFactory.Identifier(token.LeadingTrivia, "New", token.TrailingTrivia);
            return document.WithSyntaxRoot(root.ReplaceToken(token, renamed));
        }

        #endregion

    }

}
