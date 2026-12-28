using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Awaits <c>GetTestableHttpServerAsync</c> where the caller is already <c>async</c> (BREAK7004).
    /// </summary>
    /// <remarks>
    /// The compiler reports the id from <c>[Obsolete(DiagnosticId = "BREAK7004")]</c>. The fix renames the call and
    /// adds <c>await</c>. A synchronous caller is BREAK7005.
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceTestableHttpServerAsyncCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceTestableHttpServerAsyncCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The id the compiler reports a call to <c>GetTestableHttpServer</c> with.
        /// </summary>
        public const string DiagnosticId = "BREAK7004";

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Await GetTestableHttpServerAsync";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(DiagnosticId);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => BreakdanceTestableHttpServerAsyncFixAllProvider.Instance;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root is null)
            {
                return;
            }

            foreach (var diagnostic in context.Diagnostics)
            {
                var invocation = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                    .AncestorsAndSelf()
                    .OfType<InvocationExpressionSyntax>()
                    .FirstOrDefault();
                var callable = invocation is null ? null : TestableHttpServerCalls.EnclosingCallable(invocation);
                if (callable is null || !TestableHttpServerCalls.IsAsync(callable))
                {
                    continue;
                }

                context.RegisterCodeFix(
                    CodeAction.Create(Title, cancellationToken => TestableHttpServerRewriter.FixAsyncCallersAsync(context.Document, cancellationToken), nameof(BreakdanceTestableHttpServerAsyncCodeFixProvider)),
                    diagnostic);
            }
        }

        #endregion

    }

}
