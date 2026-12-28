using System;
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
using Microsoft.CodeAnalysis.Simplification;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Renames the obsolete response-cache handlers to the response snapshot handlers (BREAK7003).
    /// </summary>
    /// <remarks>
    /// The old types subclass the new ones and forward the same constructor argument.
    /// <c>ResponseFilesPath</c> returns <c>ResponseSnapshotsPath</c>. The compiler reports the id from
    /// <c>[Obsolete(DiagnosticId = "BREAK7003")]</c>.
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceResponseSnapshotCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceResponseSnapshotCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The id the compiler reports a use of the obsolete handlers with.
        /// </summary>
        public const string DiagnosticId = "BREAK7003";

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Use the response snapshot types";

        private const string ObsoleteBase = "CloudNimble.Breakdance.Assemblies.Http.TestCacheDelegatingHandlerBase";

        private const string PathProperty = "ResponseFilesPath";

        private const string PathReplacement = "ResponseSnapshotsPath";

        private static readonly Dictionary<string, string> TypeReplacements = new(StringComparer.Ordinal)
        {
            [ObsoleteBase] = "CloudNimble.Breakdance.Assemblies.Http.ResponseSnapshotHandlerBase",
            ["CloudNimble.Breakdance.Assemblies.Http.TestCacheReadDelegatingHandler"] = "CloudNimble.Breakdance.Assemblies.Http.ResponseSnapshotReplayHandler",
            ["CloudNimble.Breakdance.Assemblies.Http.TestCacheWriteDelegatingHandler"] = "CloudNimble.Breakdance.Assemblies.Http.ResponseSnapshotCaptureHandler",
        };

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(DiagnosticId);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => BreakdanceResponseSnapshotFixAllProvider.Instance;

        /// <inheritdoc />
        public override Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            context.RegisterCodeFix(
                CodeAction.Create(Title, cancellationToken => FixDocumentAsync(context.Document, cancellationToken), nameof(BreakdanceResponseSnapshotCodeFixProvider)),
                context.Diagnostics);

            return Task.CompletedTask;
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Renames every obsolete handler and <c>ResponseFilesPath</c> in a document.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="cancellationToken">A token that cancels the rename.</param>
        /// <returns>The document, renamed where a symbol matched.</returns>
        internal static async Task<Document> FixDocumentAsync(Document document, CancellationToken cancellationToken)
        {
            if (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } root
                || await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false) is not { } model)
            {
                return document;
            }

            var replacements = new Dictionary<SyntaxNode, SyntaxNode>();
            foreach (var type in root.DescendantNodes().OfType<TypeSyntax>())
            {
                if (ReplacementFor(model.GetSymbolInfo(type, cancellationToken).Symbol) is not { } name)
                {
                    continue;
                }

                var node = Outermost(type, model, cancellationToken);
                if (replacements.ContainsKey(node))
                {
                    continue;
                }

                replacements.Add(node, SyntaxFactory.ParseTypeName("global::" + name).WithTriviaFrom(node).WithAdditionalAnnotations(Simplifier.Annotation));
            }

            foreach (var identifier in root.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (model.GetSymbolInfo(identifier, cancellationToken).Symbol is IPropertySymbol { Name: PathProperty } property
                    && property.ContainingType.ToDisplayString() == ObsoleteBase)
                {
                    replacements[identifier] = SyntaxFactory.IdentifierName(PathReplacement).WithTriviaFrom(identifier);
                }
            }

            if (replacements.Count == 0)
            {
                return document;
            }

            return document.WithSyntaxRoot(root.ReplaceNodes(replacements.Keys.ToList(), (original, _) => replacements[original]));
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// The largest type syntax around <paramref name="type"/> that still names an obsolete handler.
        /// </summary>
        /// <param name="type">A type syntax that names an obsolete handler.</param>
        /// <param name="model">The document's semantic model.</param>
        /// <param name="cancellationToken">A token that cancels the walk.</param>
        /// <returns>The syntax node to replace.</returns>
        private static TypeSyntax Outermost(TypeSyntax type, SemanticModel model, CancellationToken cancellationToken)
        {
            while (type.Parent is TypeSyntax parent && ReplacementFor(model.GetSymbolInfo(parent, cancellationToken).Symbol) is not null)
            {
                type = parent;
            }

            return type;
        }

        /// <summary>
        /// The response snapshot type that replaces <paramref name="symbol"/>, when <paramref name="symbol"/> is one of the obsolete handlers.
        /// </summary>
        /// <param name="symbol">The symbol a type syntax binds to.</param>
        /// <returns>The new type's metadata name, or <see langword="null"/>.</returns>
        private static string? ReplacementFor(ISymbol? symbol) =>
            symbol is INamedTypeSymbol type && TypeReplacements.TryGetValue(type.ToDisplayString(), out var replacement) ? replacement : null;

        #endregion

    }

}
