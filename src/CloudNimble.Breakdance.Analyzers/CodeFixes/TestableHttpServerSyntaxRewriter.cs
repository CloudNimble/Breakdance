using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Rewrites matching invocations, and the synchronous callers around them.
    /// </summary>
    internal sealed class TestableHttpServerSyntaxRewriter : CSharpSyntaxRewriter
    {

        #region Fields

        private const string AsyncName = "GetTestableHttpServerAsync";

        private readonly bool _asyncCallers;

        private readonly INamedTypeSymbol _helper;

        private readonly SemanticModel _model;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="TestableHttpServerSyntaxRewriter"/> class.
        /// </summary>
        /// <param name="model">The semantic model for the document.</param>
        /// <param name="helper">The helper type that declares the synchronous overloads.</param>
        /// <param name="asyncCallers"><see langword="true"/> to rewrite calls that are already in an <c>async</c> caller.</param>
        public TestableHttpServerSyntaxRewriter(SemanticModel model, INamedTypeSymbol helper, bool asyncCallers)
        {
            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            if (helper is null)
            {
                throw new ArgumentNullException(nameof(helper));
            }

            _model = model;
            _helper = helper;
            _asyncCallers = asyncCallers;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether a rewrite introduced a <c>Task</c> return type the file did not already import.
        /// </summary>
        public bool IntroducedTask { get; private set; }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override SyntaxNode? VisitAnonymousMethodExpression(AnonymousMethodExpressionSyntax node)
        {
            if (base.VisitAnonymousMethodExpression(node) is not AnonymousMethodExpressionSyntax rewritten)
            {
                return null;
            }

            if (_asyncCallers || !ShouldConvert(node))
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

            if (_asyncCallers || !ShouldConvert(node) || node.ReturnType is null)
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

            if (_asyncCallers || !ShouldConvert(node))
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

            if (_asyncCallers || !ShouldConvert(node))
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

            if (_asyncCallers || !ShouldConvert(node))
            {
                return rewritten;
            }

            return rewritten.WithModifiers(WithAsync(rewritten.Modifiers));
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// The return type of an <c>async</c> method: <c>Task</c>, <c>Task&lt;T&gt;</c>, or the task type it already has.
        /// </summary>
        /// <param name="returnType">The synchronous return type.</param>
        /// <returns>The return type to write.</returns>
        internal TypeSyntax AsyncReturn(TypeSyntax returnType)
        {
            if (returnType is null)
            {
                throw new ArgumentNullException(nameof(returnType));
            }

            var type = _model.GetTypeInfo(returnType).Type;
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
        internal static ExpressionSyntax? AwaitCall(InvocationExpressionSyntax invocation)
        {
            if (invocation is null)
            {
                throw new ArgumentNullException(nameof(invocation));
            }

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
        internal bool IsInsideHelper(InvocationExpressionSyntax invocation)
        {
            if (invocation is null)
            {
                throw new ArgumentNullException(nameof(invocation));
            }

            var enclosing = _model.GetEnclosingSymbol(invocation.SpanStart);
            for (var type = enclosing?.ContainingType; type is not null; type = type.ContainingType)
            {
                if (SymbolEqualityComparer.Default.Equals(type, _helper))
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
        internal static bool IsTaskLike(ITypeSymbol type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            return type.OriginalDefinition is INamedTypeSymbol named
                && named.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks"
                && named.Name is "Task" or "ValueTask";
        }

        /// <summary>
        /// Whether <paramref name="invocation"/> binds to a synchronous overload.
        /// </summary>
        /// <param name="invocation">The invocation.</param>
        /// <returns><see langword="true"/> when it does.</returns>
        internal bool IsTarget(InvocationExpressionSyntax invocation)
        {
            if (invocation is null)
            {
                throw new ArgumentNullException(nameof(invocation));
            }

            return _model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && TestableHttpServerCalls.IsSyncOverload(method, _helper);
        }

        /// <summary>
        /// Replaces the invoked name with <c>GetTestableHttpServerAsync</c>.
        /// </summary>
        /// <param name="invocation">The invocation.</param>
        /// <returns>The renamed invocation, or <see langword="null"/> when the expression is not a name.</returns>
        internal static InvocationExpressionSyntax? Rename(InvocationExpressionSyntax invocation)
        {
            if (invocation is null)
            {
                throw new ArgumentNullException(nameof(invocation));
            }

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
        internal static SyntaxToken Renamed(SyntaxToken identifier) =>
            SyntaxFactory.Identifier(identifier.LeadingTrivia, AsyncName, identifier.TrailingTrivia);

        /// <summary>
        /// Whether <paramref name="callable"/> itself calls a synchronous overload and can be made <c>async</c>.
        /// </summary>
        /// <param name="callable">The original callable, before its children were rewritten.</param>
        /// <returns><see langword="true"/> when this rewrite should change it.</returns>
        internal bool ShouldConvert(SyntaxNode callable)
        {
            if (callable is null)
            {
                throw new ArgumentNullException(nameof(callable));
            }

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
        internal bool ShouldRewriteCall(InvocationExpressionSyntax invocation)
        {
            if (invocation is null)
            {
                throw new ArgumentNullException(nameof(invocation));
            }

            if (!IsTarget(invocation) || IsInsideHelper(invocation))
            {
                return false;
            }

            var callable = TestableHttpServerCalls.EnclosingCallable(invocation);
            var asyncCaller = callable is not null && TestableHttpServerCalls.IsAsync(callable);
            if (_asyncCallers)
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
        internal static SyntaxTokenList WithAsync(SyntaxTokenList modifiers)
        {
            if (modifiers.Any(SyntaxKind.AsyncKeyword))
            {
                return modifiers;
            }

            return modifiers.Add(SyntaxFactory.Token(SyntaxKind.AsyncKeyword).WithTrailingTrivia(SyntaxFactory.Space));
        }

        #endregion

    }

}
