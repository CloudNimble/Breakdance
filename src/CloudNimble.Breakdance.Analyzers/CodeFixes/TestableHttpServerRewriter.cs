using System;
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

        #region Internal Methods

        /// <summary>
        /// Rewrites the document for async callers or for synchronous callers.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="asyncCallers"><see langword="true"/> to rewrite calls that are already in an <c>async</c> caller.</param>
        /// <param name="cancellationToken">A token that cancels the rewrite.</param>
        /// <returns>The rewritten document.</returns>
        internal static async Task<Document> FixAsync(Document document, bool asyncCallers, CancellationToken cancellationToken)
        {
            if (document is null)
            {
                throw new ArgumentNullException(nameof(document));
            }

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

            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, asyncCallers);
            if (rewriter.Visit(root) is not CompilationUnitSyntax rewritten)
            {
                return document;
            }

            if (rewriter.IntroducedTask && !TaskIsInScope(model))
            {
                var directive = CodeFixLineEndings.Normalize(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("System.Threading.Tasks")), rewritten);
                rewritten = rewritten.AddUsings(directive.WithTrailingTrivia(CodeFixLineEndings.Trivia(rewritten)));
            }

            return document.WithSyntaxRoot(rewritten);
        }

        /// <summary>
        /// Whether the simple name <c>Task</c> already means <c>System.Threading.Tasks.Task</c>.
        /// </summary>
        /// <param name="model">The model for the document.</param>
        /// <returns><see langword="true"/> when a using or a global using already imports it.</returns>
        internal static bool TaskIsInScope(SemanticModel model)
        {
            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            var task = model.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
            if (task is null)
            {
                return false;
            }

            var position = model.SyntaxTree.GetRoot() is CompilationUnitSyntax root && root.Members.Count > 0
                ? root.Members[0].SpanStart
                : 0;

            return model.LookupSymbols(position, name: "Task").Any(symbol => SymbolEqualityComparer.Default.Equals(symbol, task));
        }

        #endregion

    }

}
