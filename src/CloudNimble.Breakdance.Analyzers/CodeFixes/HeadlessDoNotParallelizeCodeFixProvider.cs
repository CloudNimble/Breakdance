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
    /// Adds <c>[DoNotParallelize]</c> to a Headless MSTest class (BREAK5100).
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(HeadlessDoNotParallelizeCodeFixProvider))]
    [Shared]
    public sealed class HeadlessDoNotParallelizeCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The attribute the fix adds.
        /// </summary>
        public const string AttributeName = "DoNotParallelize";

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Add [DoNotParallelize]";

        /// <summary>
        /// The namespace of MSTest attributes.
        /// </summary>
        private const string MsTestNamespace = "Microsoft.VisualStudio.TestTools.UnitTesting";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.HeadlessMissingDoNotParallelize.Id);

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
            if (declaration is null)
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
        /// Adds <c>[DoNotParallelize]</c> and a using of MSTest when the file has none.
        /// </summary>
        private static async Task<Document> FixAsync(Document document, TypeDeclarationSyntax declaration, CancellationToken cancellationToken)
        {
            var unit = (CompilationUnitSyntax)(await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            var attribute = SyntaxFactory.Attribute(SyntaxFactory.IdentifierName(AttributeName));
            var list = SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(attribute));
            var current = declaration;
            var next = current.Modifiers.Count > 0 ? current.Modifiers[0] : current.Keyword;
            if (next.LeadingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)))
            {
                current = current.ReplaceToken(
                    next,
                    next.WithLeadingTrivia(next.LeadingTrivia.SkipWhile(trivia =>
                        trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia))));
            }

            var updated = current.AddAttributeLists(list.WithTrailingTrivia(CodeFixLineEndings.Trivia(unit)));
            unit = unit.ReplaceNode(declaration, updated)!;
            if (!unit.Usings.Any(directive => directive.Name?.ToString() == MsTestNamespace))
            {
                var lineEnding = unit.Usings.LastOrDefault()?.GetTrailingTrivia() ?? CodeFixLineEndings.Trivia(unit);
                var directive = CodeFixLineEndings.Normalize(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName(MsTestNamespace)), unit);
                unit = unit.AddUsings(directive.WithTrailingTrivia(lineEnding));
            }

            return document.WithSyntaxRoot(unit);
        }

        #endregion

    }

}
