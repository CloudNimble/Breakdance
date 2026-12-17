using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Simplification;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Replaces the obsolete <c>[BreakdanceManifestGenerator]</c> with <c>[BreakdanceBaseline]</c> (BREAK7000).
    /// </summary>
    /// <remarks>
    /// Both attributes run the method once, on the default target framework, so the replacement changes nothing else. The new
    /// name is written fully qualified and simplified afterwards, so it is as short as the file's usings allow, whatever alias
    /// or qualification the old name used.
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceManifestGeneratorCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceManifestGeneratorCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The id the compiler reports a use of <c>[BreakdanceManifestGenerator]</c> with.
        /// </summary>
        public const string DiagnosticId = "BREAK7000";

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Use [BreakdanceBaseline]";

        private static readonly NameSyntax BaselineAttributeName =
            SyntaxFactory.ParseName("global::" + BreakdanceBaselineGenerator.BaselineAttributeName);

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(DiagnosticId);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => BreakdanceManifestGeneratorFixAllProvider.Instance;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root is null)
            {
                return;
            }

            foreach (var diagnostic in context.Diagnostics)
            {
                // Only a use as an attribute can be replaced; typeof and nameof uses are left to the developer.
                var span = diagnostic.Location.SourceSpan;
                if (root.FindNode(span, getInnermostNodeForTie: true).FirstAncestorOrSelf<AttributeSyntax>() is not { } attribute
                    || !attribute.Name.Span.Contains(span))
                {
                    continue;
                }

                context.RegisterCodeFix(
                    CodeAction.Create(Title, cancellationToken => ReplaceAsync(context.Document, attribute.Name, cancellationToken), nameof(BreakdanceManifestGeneratorCodeFixProvider)),
                    diagnostic);
            }
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Creates the simplifiable full name of <c>BreakdanceBaselineAttribute</c> that replaces an attribute's name.
        /// </summary>
        /// <param name="name">The attribute's name.</param>
        /// <returns>
        /// The new name, with the old name's trivia.
        /// </returns>
        internal static NameSyntax CreateReplacement(NameSyntax name) =>
            BaselineAttributeName.WithTriviaFrom(name).WithAdditionalAnnotations(Simplifier.Annotation);

        #endregion

        #region Private Methods

        /// <summary>
        /// Replaces the attribute name with the simplifiable full name of <c>BreakdanceBaselineAttribute</c>.
        /// </summary>
        /// <param name="document">The document that contains the attribute.</param>
        /// <param name="name">The attribute's name.</param>
        /// <param name="cancellationToken">A token that cancels the replacement.</param>
        /// <returns>
        /// The document with the attribute replaced.
        /// </returns>
        private static async Task<Document> ReplaceAsync(Document document, NameSyntax name, CancellationToken cancellationToken)
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

            return document.WithSyntaxRoot(root!.ReplaceNode(name, CreateReplacement(name)));
        }

        #endregion

    }

}
