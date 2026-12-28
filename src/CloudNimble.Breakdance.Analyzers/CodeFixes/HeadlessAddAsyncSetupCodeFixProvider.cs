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
    /// Adds MSTest <c>[TestInitialize]</c> / <c>[TestCleanup]</c> methods that call the async Headless host (BREAK5102).
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(HeadlessAddAsyncSetupCodeFixProvider))]
    [Shared]
    public sealed class HeadlessAddAsyncSetupCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Call TestSetupAsync from TestInitialize";

        /// <summary>
        /// The namespace of MSTest attributes.
        /// </summary>
        private const string MsTestNamespace = "Microsoft.VisualStudio.TestTools.UnitTesting";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.HeadlessMissingAsyncSetup.Id);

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
        /// Inserts <c>SetupAsync</c> and <c>TearDownAsync</c> at the start of the class.
        /// </summary>
        private static async Task<Document> FixAsync(Document document, TypeDeclarationSyntax declaration, CancellationToken cancellationToken)
        {
            var unit = (CompilationUnitSyntax)(await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            var members = new MemberDeclarationSyntax[]
            {
                LifecycleMethod(unit, "TestInitialize", "SetupAsync", "TestSetupAsync"),
                LifecycleMethod(unit, "TestCleanup", "TearDownAsync", "TestTearDownAsync")
            };
            var updated = declaration.WithMembers(declaration.Members.InsertRange(0, members));
            unit = unit.ReplaceNode(declaration, updated)!;
            if (!unit.Usings.Any(directive => directive.Name?.ToString() == MsTestNamespace))
            {
                var lineEnding = unit.Usings.LastOrDefault()?.GetTrailingTrivia() ?? CodeFixLineEndings.Trivia(unit);
                var directive = CodeFixLineEndings.Normalize(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName(MsTestNamespace)), unit);
                unit = unit.AddUsings(directive.WithTrailingTrivia(lineEnding));
            }

            return document.WithSyntaxRoot(unit);
        }

        /// <summary>
        /// Builds <c>[attr] public Task name() => call();</c>.
        /// </summary>
        private static MethodDeclarationSyntax LifecycleMethod(SyntaxNode unit, string attributeName, string methodName, string callName)
        {
            var attribute = SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(
                SyntaxFactory.Attribute(SyntaxFactory.IdentifierName(attributeName))));
            var method = SyntaxFactory.MethodDeclaration(SyntaxFactory.ParseTypeName("global::System.Threading.Tasks.Task"), methodName)
                .AddAttributeLists(attribute)
                .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
                .WithExpressionBody(SyntaxFactory.ArrowExpressionClause(SyntaxFactory.InvocationExpression(SyntaxFactory.IdentifierName(callName))))
                .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
            return CodeFixLineEndings.Normalize(method, unit).WithTrailingTrivia(CodeFixLineEndings.Trivia(unit));
        }

        #endregion

    }

}
