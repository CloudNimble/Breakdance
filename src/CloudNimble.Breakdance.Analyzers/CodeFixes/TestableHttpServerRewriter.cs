using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Rewrites calls to the synchronous <c>GetTestableHttpServer</c> overloads.
    /// </summary>
    internal static class TestableHttpServerRewriter
    {

        #region Fields

        private const string AsyncName = "GetTestableHttpServerAsync";

        #endregion

        #region Internal Methods

        /// <summary>
        /// Rewrites every synchronous call whose caller is already <c>async</c>.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="cancellationToken">A token that cancels the rewrite.</param>
        /// <returns>The document with those calls awaited.</returns>
        internal static Task<Document> FixAsyncCallersAsync(Document document, CancellationToken cancellationToken) =>
            FixAsync(document, asyncCallers: true, cancellationToken);

        /// <summary>
        /// Makes each synchronous caller <c>async</c> and awaits the call.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="cancellationToken">A token that cancels the rewrite.</param>
        /// <returns>The document with those callers changed.</returns>
        internal static Task<Document> FixSyncCallersAsync(Document document, CancellationToken cancellationToken) =>
            FixAsync(document, asyncCallers: false, cancellationToken);

        #endregion

        #region Private Methods

        /// <summary>
        /// Rewrites the document for async callers or for synchronous callers.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="asyncCallers"><see langword="true"/> to rewrite calls that are already in an <c>async</c> caller.</param>
        /// <param name="cancellationToken">A token that cancels the rewrite.</param>
        /// <returns>The rewritten document.</returns>
        private static async Task<Document> FixAsync(Document document, bool asyncCallers, CancellationToken cancellationToken)
        {
            if (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not CompilationUnitSyntax root
                || await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false) is not { } model)
            {
                return document;
            }

            var helper = model.Compilation.GetTypeByMetadataName(TestableHttpServerCalls.HelperMetadataName);
            if (helper is null)
            {
                return document;
            }

            var rewriter = new Rewriter(model, helper, asyncCallers);
            if (rewriter.Visit(root) is not CompilationUnitSyntax rewritten)
            {
                return document;
            }

            if (rewriter.IntroducedTask && !TaskIsInScope(model))
            {
                var directive = SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("System.Threading.Tasks")).NormalizeWhitespace();
                rewritten = rewritten.AddUsings(directive.WithTrailingTrivia(SyntaxFactory.CarriageReturnLineFeed));
            }

            return document.WithSyntaxRoot(rewritten);
        }

        /// <summary>
        /// Whether the simple name <c>Task</c> already means <c>System.Threading.Tasks.Task</c>.
        /// </summary>
        /// <param name="model">The model for the document.</param>
        /// <returns><see langword="true"/> when a using or a global using already imports it.</returns>
        private static bool TaskIsInScope(SemanticModel model)
        {
            var task = model.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
            if (task is null)
            {
                return false;
            }

            return model.LookupSymbols(0, name: "Task").Any(symbol => SymbolEqualityComparer.Default.Equals(symbol, task));
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Rewrites matching invocations, and the synchronous callers around them.
        /// </summary>
        private sealed class Rewriter(SemanticModel model, INamedTypeSymbol helper, bool asyncCallers) : CSharpSyntaxRewriter
        {

            /// <summary>
            /// Gets whether a rewrite introduced a <c>Task</c> return type the file did not already import.
            /// </summary>
            public bool IntroducedTask { get; private set; }

            /// <inheritdoc />
            public override SyntaxNode? VisitAnonymousMethodExpression(AnonymousMethodExpressionSyntax node)
            {
                if (base.VisitAnonymousMethodExpression(node) is not AnonymousMethodExpressionSyntax rewritten)
                {
                    return null;
                }

                if (asyncCallers || !ShouldConvert(node))
                {
                    return rewritten;
                }

                if (rewritten.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword))
                {
                    return rewritten;
                }

                return rewritten.WithAsyncKeyword(SyntaxFactory.Token(SyntaxKind.AsyncKeyword).WithTrailingTrivia(SyntaxFactory.Space));
            }

            /// <inheritdoc />
            public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node)
            {
                if (base.VisitInvocationExpression(node) is not InvocationExpressionSyntax rewritten)
                {
                    return null;
                }

                if (!ShouldRewriteCall(node))
                {
                    return rewritten;
                }

                return AwaitCall(rewritten) ?? rewritten;
            }

            /// <inheritdoc />
            public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
            {
                if (base.VisitLocalFunctionStatement(node) is not LocalFunctionStatementSyntax rewritten)
                {
                    return null;
                }

                if (asyncCallers || !ShouldConvert(node) || node.ReturnType is null)
                {
                    return rewritten;
                }

                return rewritten.WithModifiers(WithAsync(rewritten.Modifiers)).WithReturnType(AsyncReturn(node.ReturnType));
            }

            /// <inheritdoc />
            public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
            {
                if (base.VisitMethodDeclaration(node) is not MethodDeclarationSyntax rewritten)
                {
                    return null;
                }

                if (asyncCallers || !ShouldConvert(node))
                {
                    return rewritten;
                }

                return rewritten.WithModifiers(WithAsync(rewritten.Modifiers)).WithReturnType(AsyncReturn(node.ReturnType));
            }

            /// <inheritdoc />
            public override SyntaxNode? VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
            {
                if (base.VisitParenthesizedLambdaExpression(node) is not ParenthesizedLambdaExpressionSyntax rewritten)
                {
                    return null;
                }

                if (asyncCallers || !ShouldConvert(node))
                {
                    return rewritten;
                }

                return rewritten.WithModifiers(WithAsync(rewritten.Modifiers));
            }

            /// <inheritdoc />
            public override SyntaxNode? VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
            {
                if (base.VisitSimpleLambdaExpression(node) is not SimpleLambdaExpressionSyntax rewritten)
                {
                    return null;
                }

                if (asyncCallers || !ShouldConvert(node))
                {
                    return rewritten;
                }

                return rewritten.WithModifiers(WithAsync(rewritten.Modifiers));
            }

            /// <summary>
            /// The return type of an <c>async</c> method: <c>Task</c>, <c>Task&lt;T&gt;</c>, or the task type it already has.
            /// </summary>
            /// <param name="returnType">The synchronous return type.</param>
            /// <returns>The return type to write.</returns>
            private TypeSyntax AsyncReturn(TypeSyntax returnType)
            {
                var type = model.GetTypeInfo(returnType).Type;
                if (returnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword }
                    || type?.SpecialType == SpecialType.System_Void)
                {
                    IntroducedTask = true;
                    return SyntaxFactory.IdentifierName("Task").WithTriviaFrom(returnType);
                }

                if (type is not null && IsTaskLike(type))
                {
                    return returnType;
                }

                IntroducedTask = true;
                var generic = SyntaxFactory.GenericName(
                    SyntaxFactory.Identifier("Task"),
                    SyntaxFactory.TypeArgumentList(SyntaxFactory.SingletonSeparatedList<TypeSyntax>(returnType.WithoutTrivia())));

                return generic.WithTriviaFrom(returnType);
            }

            /// <summary>
            /// Wraps a renamed invocation in <c>await</c>, keeping the invocation when it is already awaited.
            /// </summary>
            /// <param name="invocation">The invocation, after its arguments have been visited.</param>
            /// <returns>The awaited call, or <see langword="null"/> when the name could not be changed.</returns>
            private static ExpressionSyntax? AwaitCall(InvocationExpressionSyntax invocation)
            {
                var renamed = Rename(invocation);
                if (renamed is null)
                {
                    return null;
                }

                if (invocation.Parent is AwaitExpressionSyntax)
                {
                    return renamed;
                }

                var awaited = SyntaxFactory.AwaitExpression(
                    SyntaxFactory.Token(SyntaxKind.AwaitKeyword).WithTrailingTrivia(SyntaxFactory.Space),
                    renamed.WithoutLeadingTrivia());

                return awaited.WithLeadingTrivia(invocation.GetLeadingTrivia()).WithTrailingTrivia(invocation.GetTrailingTrivia());
            }

            /// <summary>
            /// Whether <paramref name="invocation"/> is inside the helper type that declares the overloads.
            /// </summary>
            /// <param name="invocation">The invocation.</param>
            /// <returns><see langword="true"/> when an enclosing type is the helper.</returns>
            private bool IsInsideHelper(InvocationExpressionSyntax invocation)
            {
                var enclosing = model.GetEnclosingSymbol(invocation.SpanStart);
                for (var type = enclosing?.ContainingType; type is not null; type = type.ContainingType)
                {
                    if (SymbolEqualityComparer.Default.Equals(type, helper))
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>
            /// Whether <paramref name="type"/> is <c>Task</c> or <c>ValueTask</c>, including the generic forms.
            /// </summary>
            /// <param name="type">The return type.</param>
            /// <returns><see langword="true"/> when the method can become <c>async</c> without a new return type.</returns>
            private static bool IsTaskLike(ITypeSymbol type)
            {
                var display = type.OriginalDefinition.ToDisplayString();

                return display is "System.Threading.Tasks.Task"
                    or "System.Threading.Tasks.Task<T>"
                    or "System.Threading.Tasks.ValueTask"
                    or "System.Threading.Tasks.ValueTask<T>";
            }

            /// <summary>
            /// Whether <paramref name="invocation"/> binds to a synchronous overload.
            /// </summary>
            /// <param name="invocation">The invocation.</param>
            /// <returns><see langword="true"/> when it does.</returns>
            private bool IsTarget(InvocationExpressionSyntax invocation) =>
                model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && TestableHttpServerCalls.IsSyncOverload(method, helper);

            /// <summary>
            /// Replaces the invoked name with <c>GetTestableHttpServerAsync</c>.
            /// </summary>
            /// <param name="invocation">The invocation.</param>
            /// <returns>The renamed invocation, or <see langword="null"/> when the expression is not a name.</returns>
            private static InvocationExpressionSyntax? Rename(InvocationExpressionSyntax invocation)
            {
                ExpressionSyntax? expression = invocation.Expression switch
                {
                    IdentifierNameSyntax name => name.WithIdentifier(Renamed(name.Identifier)),
                    MemberAccessExpressionSyntax access when access.Name is IdentifierNameSyntax name => access.WithName(name.WithIdentifier(Renamed(name.Identifier))),
                    MemberBindingExpressionSyntax binding when binding.Name is IdentifierNameSyntax name => binding.WithName(name.WithIdentifier(Renamed(name.Identifier))),
                    _ => null,
                };
                if (expression is null)
                {
                    return null;
                }

                return invocation.WithExpression(expression);
            }

            /// <summary>
            /// The identifier token for <c>GetTestableHttpServerAsync</c>, keeping the original trivia.
            /// </summary>
            /// <param name="identifier">The synchronous method's identifier.</param>
            /// <returns>The new token.</returns>
            private static SyntaxToken Renamed(SyntaxToken identifier) =>
                SyntaxFactory.Identifier(identifier.LeadingTrivia, AsyncName, identifier.TrailingTrivia);

            /// <summary>
            /// Whether <paramref name="callable"/> itself calls a synchronous overload and can be made <c>async</c>.
            /// </summary>
            /// <param name="callable">The original callable, before its children were rewritten.</param>
            /// <returns><see langword="true"/> when this rewrite should change it.</returns>
            private bool ShouldConvert(SyntaxNode callable)
            {
                if (TestableHttpServerCalls.IsAsync(callable) || !TestableHttpServerCalls.CanMakeAsync(callable))
                {
                    return false;
                }

                return callable.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(invocation =>
                    ShouldRewriteCall(invocation) && TestableHttpServerCalls.EnclosingCallable(invocation) == callable);
            }

            /// <summary>
            /// Whether this rewriter should change <paramref name="invocation"/>.
            /// </summary>
            /// <param name="invocation">The original invocation.</param>
            /// <returns><see langword="true"/> when the call matches the rewriter's caller kind.</returns>
            private bool ShouldRewriteCall(InvocationExpressionSyntax invocation)
            {
                if (!IsTarget(invocation) || IsInsideHelper(invocation))
                {
                    return false;
                }

                var callable = TestableHttpServerCalls.EnclosingCallable(invocation);
                var asyncCaller = callable is not null && TestableHttpServerCalls.IsAsync(callable);
                if (asyncCallers)
                {
                    return asyncCaller;
                }

                return !asyncCaller && callable is not null && TestableHttpServerCalls.CanMakeAsync(callable);
            }

            /// <summary>
            /// <paramref name="modifiers"/> with <c>async</c> at the end.
            /// </summary>
            /// <param name="modifiers">The modifiers already on the member.</param>
            /// <returns>The modifiers, unchanged when <c>async</c> is already present.</returns>
            private static SyntaxTokenList WithAsync(SyntaxTokenList modifiers)
            {
                if (modifiers.Any(SyntaxKind.AsyncKeyword))
                {
                    return modifiers;
                }

                return modifiers.Add(SyntaxFactory.Token(SyntaxKind.AsyncKeyword).WithTrailingTrivia(SyntaxFactory.Space));
            }

        }

        #endregion

    }

}
