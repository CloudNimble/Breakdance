using System.Collections.Immutable;
using System.Composition;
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
    /// Replaces sync <c>TestSetup</c> / <c>TestTearDown</c> with the async methods (BREAK5101).
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(HeadlessReplaceSyncSetupCodeFixProvider))]
    [Shared]
    public sealed class HeadlessReplaceSyncSetupCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Call the async Headless setup method";

        /// <summary>
        /// The sync setup method name.
        /// </summary>
        private const string TestSetupMethodName = "TestSetup";

        /// <summary>
        /// The async setup method name.
        /// </summary>
        private const string TestSetupAsyncMethodName = "TestSetupAsync";

        /// <summary>
        /// The sync teardown method name.
        /// </summary>
        private const string TestTearDownMethodName = "TestTearDown";

        /// <summary>
        /// The async teardown method name.
        /// </summary>
        private const string TestTearDownAsyncMethodName = "TestTearDownAsync";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } =
            ImmutableArray.Create(BreakdanceDiagnostics.HeadlessSyncSetup.Id);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            var diagnostic = context.Diagnostics[0];
            if (root?.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
            {
                return;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, cancellationToken => FixAsync(context.Document, invocation, cancellationToken), Title),
                diagnostic);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Replaces the sync call with the async method and makes the containing method return <c>Task</c>.
        /// </summary>
        private static async Task<Document> FixAsync(Document document, InvocationExpressionSyntax invocation, CancellationToken cancellationToken)
        {
            var root = (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            var asyncName = invocation.ToString().Contains(TestTearDownMethodName) ? TestTearDownAsyncMethodName : TestSetupAsyncMethodName;
            var asyncInvocation = ReplaceName(invocation, asyncName);
            var method = invocation.FirstAncestorOrSelf<MethodDeclarationSyntax>();
            if (method is null)
            {
                return document.WithSyntaxRoot(root.ReplaceNode(invocation, asyncInvocation));
            }

            SyntaxNode updatedMethod = method.ExpressionBody is not null
                ? method.WithExpressionBody(method.ExpressionBody.WithExpression(asyncInvocation))
                    .WithReturnType(TaskType(method.ReturnType))
                : ReplaceStatement(method, invocation, asyncInvocation);

            return document.WithSyntaxRoot(root.ReplaceNode(method, updatedMethod));
        }

        /// <summary>
        /// Replaces the identifier of a <c>TestSetup()</c> or <c>this.TestSetup()</c> call.
        /// </summary>
        private static InvocationExpressionSyntax ReplaceName(InvocationExpressionSyntax invocation, string asyncName)
        {
            ExpressionSyntax expression = invocation.Expression is MemberAccessExpressionSyntax access
                ? access.WithName(SyntaxFactory.IdentifierName(asyncName).WithTriviaFrom(access.Name))
                : SyntaxFactory.IdentifierName(asyncName).WithTriviaFrom(invocation.Expression);
            return invocation.WithExpression(expression);
        }

        /// <summary>
        /// Replaces a statement call with <c>return TestSetupAsync();</c> and changes the method's return type to <c>Task</c>.
        /// </summary>
        private static MethodDeclarationSyntax ReplaceStatement(
            MethodDeclarationSyntax method,
            InvocationExpressionSyntax invocation,
            InvocationExpressionSyntax asyncInvocation)
        {
            var statement = invocation.FirstAncestorOrSelf<ExpressionStatementSyntax>();
            if (statement is null)
            {
                return method.ReplaceNode(invocation, asyncInvocation).WithReturnType(TaskType(method.ReturnType));
            }

            var replacement = SyntaxFactory.ReturnStatement(asyncInvocation.WithoutLeadingTrivia())
                .WithTriviaFrom(statement);
            return method.ReplaceNode(statement, replacement).WithReturnType(TaskType(method.ReturnType));
        }

        /// <summary>
        /// Returns a <c>Task</c> type with the trivia of <paramref name="original"/>.
        /// </summary>
        private static TypeSyntax TaskType(TypeSyntax original) =>
            SyntaxFactory.ParseTypeName("global::System.Threading.Tasks.Task").WithTriviaFrom(original);

        #endregion

    }

}
