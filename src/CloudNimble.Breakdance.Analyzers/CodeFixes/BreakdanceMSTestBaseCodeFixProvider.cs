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
    /// Moves a test class off the obsolete <c>BreakdanceMSTestBase</c> (BREAK7001).
    /// </summary>
    /// <remarks>
    /// The class then derives from <c>BreakdanceTestBase</c>, and reads of the inherited <c>TestContext</c> property anywhere in the
    /// project, through a bare name, <c>this.</c> or <c>base.</c>, read the generated <c>CurrentTestContext</c> instead; a bare
    /// <c>TestContext</c> would otherwise bind to MSTest's type. Assignments, <c>nameof</c> and reads through another instance are
    /// left for the developer. Usings of the legacy namespace are removed from the files it touches, because the package that
    /// declares it is removed next.
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceMSTestBaseCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceMSTestBaseCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Use BreakdanceTestBase and CurrentTestContext";

        /// <summary>
        /// The base class to use instead; the fix adds a using of its namespace when the file has none.
        /// </summary>
        private const string BreakdanceTestBaseName = "BreakdanceTestBase";

        /// <summary>
        /// The name of the property <c>BreakdanceMSTestBase</c> declares.
        /// </summary>
        private const string TestContextPropertyName = "TestContext";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(BreakdanceDiagnostics.LegacyMSTestBase.Id);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root?.FindNode(context.Span, getInnermostNodeForTie: true) is TypeSyntax { Parent: SimpleBaseTypeSyntax } baseType)
            {
                var action = CodeAction.Create(Title, cancellationToken => FixAsync(context.Document, baseType, cancellationToken), Title);
                context.RegisterCodeFix(action, context.Diagnostics);
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Replaces the base class and rewrites reads of the inherited property in every document of the project.
        /// </summary>
        /// <param name="document">The document that declares the class.</param>
        /// <param name="baseType">The <c>BreakdanceMSTestBase</c> entry in its base list.</param>
        /// <param name="cancellationToken">A token that cancels the fix.</param>
        /// <returns>
        /// The changed solution.
        /// </returns>
        private static async Task<Solution> FixAsync(Document document, TypeSyntax baseType, CancellationToken cancellationToken)
        {
            var solution = document.Project.Solution;
            var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (semanticModel?.GetTypeInfo(baseType, cancellationToken).Type is not { } legacyBase)
            {
                return solution;
            }

            var legacyNamespace = legacyBase.ContainingNamespace.ToDisplayString();
            foreach (var current in document.Project.Documents)
            {
                if (await current.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not CompilationUnitSyntax root
                    || await current.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false) is not { } model)
                {
                    continue;
                }

                var nodes = new List<SyntaxNode>();
                foreach (var name in root.DescendantNodes().OfType<IdentifierNameSyntax>())
                {
                    if (name.Identifier.ValueText == TestContextPropertyName
                        && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name, cancellationToken).Symbol?.ContainingType, legacyBase)
                        && GetRead(name) is { } read
                        && IsRewritable(read))
                    {
                        nodes.Add(read);
                    }
                }

                if (current.Id == document.Id)
                {
                    nodes.Add(baseType);
                }

                if (nodes.Count == 0)
                {
                    continue;
                }

                root = root.ReplaceNodes(nodes, (original, _) =>
                {
                    var replacement = original == baseType ? BreakdanceTestBaseName : BreakdanceTestContextGenerator.PropertyName;
                    return SyntaxFactory.IdentifierName(replacement).WithTriviaFrom(original);
                });

                var legacyUsings = root.Usings.Where(directive => directive.Name?.ToString() == legacyNamespace);
                root = root.RemoveNodes(legacyUsings, SyntaxRemoveOptions.KeepNoTrivia)!;
                if (current.Id == document.Id && !root.Usings.Any(directive => directive.Name?.ToString() == BreakdanceNames.AssembliesNamespace))
                {
                    // The new using takes the line ending of the file's last one, so it matches the file's style.
                    var lineEnding = root.Usings.LastOrDefault()?.GetTrailingTrivia()
                        ?? SyntaxFactory.TriviaList(SyntaxFactory.ElasticCarriageReturnLineFeed);
                    var directive = SyntaxFactory.UsingDirective(SyntaxFactory.ParseName(BreakdanceNames.AssembliesNamespace)).NormalizeWhitespace();
                    root = root.AddUsings(directive.WithTrailingTrivia(lineEnding));
                }

                solution = solution.WithDocumentSyntaxRoot(current.Id, root);
            }

            return solution;
        }

        /// <summary>
        /// Gets the expression that reads the property: the bare name, or <c>this.TestContext</c> and <c>base.TestContext</c>.
        /// </summary>
        /// <param name="name">The property's name at the use.</param>
        /// <returns>
        /// The expression, or <see langword="null"/> when the property is read through another instance.
        /// </returns>
        private static ExpressionSyntax? GetRead(IdentifierNameSyntax name) => name.Parent switch
        {
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax } access when access.Name == name => access,
            MemberAccessExpressionSyntax access when access.Name == name => null,
            _ => name,
        };

        /// <summary>
        /// Determines whether <c>CurrentTestContext</c> can stand in for a read of the property.
        /// </summary>
        /// <param name="read">The expression that reads the property.</param>
        /// <returns>
        /// <see langword="false"/> if the read is the target of an assignment or inside a <c>nameof</c>; otherwise, <see langword="true"/>.
        /// </returns>
        private static bool IsRewritable(ExpressionSyntax read)
        {
            var isAssigned = read.Parent is AssignmentExpressionSyntax assignment && assignment.Left == read;
            var isInNameof = read.Ancestors()
                .OfType<InvocationExpressionSyntax>()
                .Any(invocation => invocation.Expression is IdentifierNameSyntax { Identifier.ValueText: "nameof" });

            return !isAssigned && !isInNameof;
        }

        #endregion

    }

}
