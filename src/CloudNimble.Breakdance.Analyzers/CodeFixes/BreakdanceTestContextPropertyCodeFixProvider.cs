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
    /// Removes a redeclared MSTest <c>TestContext</c> property and rewrites its reads to <c>CurrentTestContext</c> (BREAK5400).
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceTestContextPropertyCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceTestContextPropertyCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Remove the TestContext property";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.TestContextProperty.Id);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => BreakdanceTestContextPropertyFixAllProvider.Instance;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root?.FindNode(context.Span).FirstAncestorOrSelf<PropertyDeclarationSyntax>() is not { } property)
            {
                return;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, cancellationToken => FixAsync(context.Document.Project, [property.Identifier.Span], context.Document.Id, cancellationToken), Title),
                context.Diagnostics);
        }

        /// <summary>
        /// Removes the properties at <paramref name="spans"/> in <paramref name="documentId"/> and rewrites reads of those properties
        /// in the project.
        /// </summary>
        /// <param name="project">The project that declares the properties.</param>
        /// <param name="spans">The property declaration spans to remove.</param>
        /// <param name="documentId">The document that declares them. Fix All passes each document in its own call.</param>
        /// <param name="cancellationToken">A token that cancels the fix.</param>
        /// <returns>The changed solution.</returns>
        internal static async Task<Solution> FixAsync(
            Project project,
            IReadOnlyCollection<Microsoft.CodeAnalysis.Text.TextSpan> spans,
            DocumentId documentId,
            CancellationToken cancellationToken)
        {
            var declaring = project.GetDocument(documentId);
            if (declaring is null
                || await declaring.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } declaringRoot
                || await declaring.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false) is not { } declaringModel)
            {
                return project.Solution;
            }

            var properties = declaringRoot.DescendantNodes().OfType<PropertyDeclarationSyntax>()
                .Where(property => spans.Contains(property.Identifier.Span))
                .Select(property => declaringModel.GetDeclaredSymbol(property, cancellationToken))
                .OfType<IPropertySymbol>()
                .ToList();
            if (properties.Count == 0)
            {
                return project.Solution;
            }

            var solution = project.Solution;
            foreach (var current in project.Solution.Projects.SelectMany(item => item.Documents))
            {
                if (await current.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } root
                    || await current.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false) is not { } model)
                {
                    continue;
                }

                var nodes = new List<SyntaxNode>();
                foreach (var name in root.DescendantNodes().OfType<IdentifierNameSyntax>())
                {
                    if (name.Identifier.ValueText != "TestContext")
                    {
                        continue;
                    }

                    var symbol = model.GetSymbolInfo(name, cancellationToken).Symbol;
                    if (properties.Any(property => SymbolEqualityComparer.Default.Equals(symbol, property))
                        && Read(name) is { } read)
                    {
                        nodes.Add(read);
                    }
                }

                var propertiesToRemove = current.Id == documentId
                    ? root.DescendantNodes().OfType<PropertyDeclarationSyntax>().Where(property => spans.Contains(property.Identifier.Span)).ToList()
                    : [];
                if (nodes.Count == 0 && propertiesToRemove.Count == 0)
                {
                    continue;
                }

                var reads = new SyntaxAnnotation();
                var removed = new SyntaxAnnotation();
                if (nodes.Count > 0 || propertiesToRemove.Count > 0)
                {
                    root = root.ReplaceNodes(nodes.Concat(propertiesToRemove), (original, _) => original is PropertyDeclarationSyntax
                        ? original.WithAdditionalAnnotations(removed)
                        : original.WithAdditionalAnnotations(reads));
                }

                var readNodes = root.GetAnnotatedNodes(reads).ToList();
                if (readNodes.Count > 0)
                {
                    root = root.ReplaceNodes(readNodes, (original, _) =>
                        SyntaxFactory.IdentifierName(BreakdanceTestContextGenerator.PropertyName).WithTriviaFrom(original));
                }

                var propertyNodes = root.GetAnnotatedNodes(removed).ToList();
                if (propertyNodes.Count > 0)
                {
                    root = root.RemoveNodes(propertyNodes, SyntaxRemoveOptions.KeepNoTrivia)!;
                }

                solution = solution.WithDocumentSyntaxRoot(current.Id, root);
            }

            return solution;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// The expression that reads the property: the bare name, or <c>this.TestContext</c> and <c>base.TestContext</c>.
        /// </summary>
        /// <param name="name">The property name.</param>
        /// <returns>The expression to replace, or <see langword="null"/> for a read through another instance.</returns>
        private static ExpressionSyntax? Read(IdentifierNameSyntax name) => name.Parent switch
        {
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax } access when access.Name == name => access,
            MemberAccessExpressionSyntax access when access.Name == name => null,
            _ => name,
        };

        #endregion

    }

}
