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
    /// Makes a synchronous caller of <c>GetTestableHttpServer</c> into an <c>async</c> method (BREAK7005).
    /// </summary>
    /// <remarks>
    /// The fix adds <c>async</c>, changes a <c>void</c> return to <c>Task</c> and any other return to
    /// <c>Task&lt;T&gt;</c>, and awaits <c>GetTestableHttpServerAsync</c>. A constructor, accessor, or field has no fix.
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceTestableHttpServerSyncCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceTestableHttpServerSyncCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The id <see cref="BreakdanceTestableHttpServerAnalyzer"/> reports a synchronous caller with.
        /// </summary>
        public const string DiagnosticId = "BREAK7005";

        /// <summary>
        /// The title of the code fix.
        /// </summary>
        public const string Title = "Make this async";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(DiagnosticId);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => BreakdanceTestableHttpServerSyncFixAllProvider.Instance;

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
                if (callable is null || !TestableHttpServerCalls.CanMakeAsync(callable) || TestableHttpServerCalls.IsAsync(callable))
                {
                    continue;
                }

                context.RegisterCodeFix(
                    CodeAction.Create(Title, cancellationToken => TestableHttpServerRewriter.FixSyncCallersAsync(context.Document, cancellationToken), nameof(BreakdanceTestableHttpServerSyncCodeFixProvider)),
                    diagnostic);
            }
        }

        #endregion

    }

}
