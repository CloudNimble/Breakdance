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
    /// Adds <c>partial</c> to a class that holds a <c>[BreakdanceBaseline]</c> method (BREAK1102).
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdancePartialClassCodeFixProvider))]
    [Shared]
    public sealed class BreakdancePartialClassCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Make the class partial";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.BaselineDeclaringTypeNotPartial.Id);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            var diagnostic = context.Diagnostics[0];
            var node = root?.FindNode(diagnostic.Location.SourceSpan);
            var declaration = node?.FirstAncestorOrSelf<TypeDeclarationSyntax>() ?? node as TypeDeclarationSyntax;
            if (declaration is null || declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
            {
                return;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, cancellationToken => FixAsync(context.Document, declaration, cancellationToken), Title),
                diagnostic);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Adds the <c>partial</c> modifier to <paramref name="declaration"/>.
        /// </summary>
        /// <param name="document">The document that contains the type.</param>
        /// <param name="declaration">The type that is missing <c>partial</c>.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The document with <c>partial</c> added.</returns>
        private static async Task<Document> FixAsync(Document document, TypeDeclarationSyntax declaration, CancellationToken cancellationToken)
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var partial = SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space);
            var updated = declaration.AddModifiers(partial);
            return document.WithSyntaxRoot(root!.ReplaceNode(declaration, updated));
        }

        #endregion

    }

}
