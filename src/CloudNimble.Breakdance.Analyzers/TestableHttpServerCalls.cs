using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Recognizes calls to the synchronous <c>AspNetCoreTestHelpers.GetTestableHttpServer</c> overloads.
    /// </summary>
    /// <remarks>
    /// This type stays free of workspace types. An analyzer that referenced a type touching <c>Document</c> would fail
    /// RS1022, because the command-line compiler does not load workspaces.
    /// </remarks>
    internal static class TestableHttpServerCalls
    {

        #region Fields

        /// <summary>
        /// The metadata name of the type that declares the overloads.
        /// </summary>
        internal const string HelperMetadataName = "CloudNimble.Breakdance.AspNetCore.AspNetCoreTestHelpers";

        private const string SyncName = "GetTestableHttpServer";

        #endregion

        #region Internal Methods

        /// <summary>
        /// Whether <paramref name="callable"/> can be given the <c>async</c> modifier.
        /// </summary>
        /// <param name="callable">The method, local function, lambda, or other enclosing node.</param>
        /// <returns><see langword="true"/> for a method, local function, or anonymous function.</returns>
        internal static bool CanMakeAsync(SyntaxNode callable)
        {
            if (callable is null)
            {
                throw new ArgumentNullException(nameof(callable));
            }

            return callable is MethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax;
        }

        /// <summary>
        /// The name used in the diagnostic for the caller that contains <paramref name="node"/>.
        /// </summary>
        /// <param name="node">A node inside the caller.</param>
        /// <returns>The method name, <c>lambda</c>, or <c>This call</c>.</returns>
        internal static string CallerName(SyntaxNode node)
        {
            if (node is null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            return EnclosingCallable(node) switch
            {
                MethodDeclarationSyntax method => method.Identifier.ValueText,
                LocalFunctionStatementSyntax local => local.Identifier.ValueText,
                null => "This call",
                _ => "lambda",
            };
        }

        /// <summary>
        /// The nearest method, local function, lambda, constructor, or accessor around <paramref name="node"/>.
        /// </summary>
        /// <param name="node">The node to walk from.</param>
        /// <returns>The callable, or <see langword="null"/> when the node is in a field or similar.</returns>
        internal static SyntaxNode? EnclosingCallable(SyntaxNode node)
        {
            if (node is null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            for (var current = node.Parent; current is not null; current = current.Parent)
            {
                if (current is MethodDeclarationSyntax
                    or LocalFunctionStatementSyntax
                    or AnonymousFunctionExpressionSyntax
                    or ConstructorDeclarationSyntax
                    or DestructorDeclarationSyntax
                    or AccessorDeclarationSyntax)
                {
                    return current;
                }
            }

            return null;
        }

        /// <summary>
        /// Whether <paramref name="callable"/> is declared <c>async</c>.
        /// </summary>
        /// <param name="callable">The enclosing callable.</param>
        /// <returns><see langword="true"/> when it already has the <c>async</c> modifier.</returns>
        internal static bool IsAsync(SyntaxNode callable)
        {
            if (callable is null)
            {
                throw new ArgumentNullException(nameof(callable));
            }

            return callable switch
            {
                MethodDeclarationSyntax method => method.Modifiers.Any(SyntaxKind.AsyncKeyword),
                LocalFunctionStatementSyntax local => local.Modifiers.Any(SyntaxKind.AsyncKeyword),
                AnonymousFunctionExpressionSyntax anonymous => anonymous.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
                _ => false,
            };
        }

        /// <summary>
        /// Whether <paramref name="symbol"/> is one of the four synchronous overloads.
        /// </summary>
        /// <param name="symbol">The invoked method.</param>
        /// <param name="helper">The helper type, or <see langword="null"/> when the compilation does not reference it.</param>
        /// <returns><see langword="true"/> when the symbol is a synchronous overload on that type.</returns>
        internal static bool IsSyncOverload(IMethodSymbol symbol, INamedTypeSymbol? helper)
        {
            if (symbol is null)
            {
                throw new ArgumentNullException(nameof(symbol));
            }

            return helper is not null && symbol.Name == SyncName && SymbolEqualityComparer.Default.Equals(symbol.ContainingType, helper);
        }

        #endregion

    }

}
