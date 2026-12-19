using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.Text;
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
        public override FixAllProvider GetFixAllProvider() => BreakdanceMSTestBaseFixAllProvider.Instance;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root?.FindNode(context.Span, getInnermostNodeForTie: true) is TypeSyntax { Parent: SimpleBaseTypeSyntax } baseType)
            {
                var action = CodeAction.Create(
                    Title,
                    cancellationToken => FixAsync(context.Document.Project, [(context.Document.Id, baseType.Span)], cancellationToken),
                    Title);
                context.RegisterCodeFix(action, context.Diagnostics);
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Replaces each listed base and rewrites reads of the inherited property in the project.
        /// </summary>
        /// <param name="project">The project that contains the classes.</param>
        /// <param name="bases">The base-list entries to replace, by document and span.</param>
        /// <param name="cancellationToken">A token that cancels the fix.</param>
        /// <returns>The changed solution.</returns>
        internal static async Task<Solution> FixAsync(
            Project project,
            IReadOnlyCollection<(DocumentId DocumentId, TextSpan Span)> bases,
            CancellationToken cancellationToken)
        {
            var solution = project.Solution;
            INamedTypeSymbol? legacyBase = null;
            foreach (var current in project.Documents)
            {
                if (await current.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } root
                    || await current.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false) is not { } model)
                {
                    continue;
                }

                legacyBase = root.DescendantNodes().OfType<TypeSyntax>()
                    .Where(type => type.Parent is SimpleBaseTypeSyntax && bases.Contains((current.Id, type.Span)))
                    .Select(type => model.GetTypeInfo(type, cancellationToken).Type)
                    .OfType<INamedTypeSymbol>()
                    .FirstOrDefault();
                if (legacyBase is not null)
                {
                    break;
                }
            }

            if (legacyBase is null)
            {
                return solution;
            }

            foreach (var current in project.Documents)
            {
                if (await current.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not CompilationUnitSyntax root
                    || await current.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false) is not { } model)
                {
                    continue;
                }

                var baseTypes = root.DescendantNodes().OfType<TypeSyntax>()
                    .Where(type => type.Parent is SimpleBaseTypeSyntax && bases.Contains((current.Id, type.Span)))
                    .ToList();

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

                nodes.AddRange(baseTypes);
                if (nodes.Count == 0)
                {
                    continue;
                }

                var legacyNamespace = legacyBase.ContainingNamespace.ToDisplayString();
                var replacedBases = new HashSet<SyntaxNode>(baseTypes);
                root = root.ReplaceNodes(nodes, (original, _) =>
                {
                    var replacement = replacedBases.Contains(original) ? BreakdanceTestBaseName : BreakdanceTestContextGenerator.PropertyName;
                    return SyntaxFactory.IdentifierName(replacement).WithTriviaFrom(original);
                });

                if (!root.DescendantNodes().OfType<IdentifierNameSyntax>().Any(name => name.Identifier.ValueText == legacyBase.Name))
                {
                    var legacyUsings = root.Usings.Where(directive => directive.Name?.ToString() == legacyNamespace).ToList();
                    if (legacyUsings.Count > 0)
                    {
                        root = root.RemoveNodes(legacyUsings, SyntaxRemoveOptions.KeepNoTrivia)!;
                    }
                }

                if (baseTypes.Count > 0 && !root.Usings.Any(directive => directive.Name?.ToString() == BreakdanceNames.AssembliesNamespace))
                {
                    var directive = SyntaxFactory.UsingDirective(SyntaxFactory.ParseName(BreakdanceNames.AssembliesNamespace)).NormalizeWhitespace();
                    var trailing = root.Usings.LastOrDefault() is { } previous ? previous.GetTrailingTrivia() : LineEnding(root);
                    directive = directive.WithTrailingTrivia(trailing);
                    root = root.AddUsings(directive);
                }

                solution = solution.WithDocumentSyntaxRoot(current.Id, root);
                project = solution.GetProject(project.Id)!;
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

        /// <summary>
        /// The line ending already used in <paramref name="root"/>, so a using added to a file that no longer has one stays on its own line.
        /// </summary>
        /// <param name="root">The file.</param>
        /// <returns>
        /// One end-of-line trivia matching the file, or a carriage return and line feed when the file has none.
        /// </returns>
        private static SyntaxTriviaList LineEnding(SyntaxNode root)
        {
            var existing = root.DescendantTrivia().FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));
            var text = existing.RawKind == 0 ? "\r\n" : existing.ToString();

            return SyntaxFactory.TriviaList(SyntaxFactory.EndOfLine(text));
        }

        #endregion

    }

}
