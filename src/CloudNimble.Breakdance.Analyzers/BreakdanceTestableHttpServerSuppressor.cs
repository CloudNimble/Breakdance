using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Hides the compiler's BREAK7004 when the caller is synchronous.
    /// </summary>
    /// <remarks>
    /// BREAK7005 reports that caller and offers the fix that changes its signature. An <c>async</c> caller keeps
    /// BREAK7004, whose fix only rewrites the call.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceTestableHttpServerSuppressor : DiagnosticSuppressor
    {

        #region Fields

        private static readonly SuppressionDescriptor SyncCaller = new(
            "BREAK7004SYNC",
            "BREAK7004",
            "A synchronous caller is reported as BREAK7005.");

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } = ImmutableArray.Create(SyncCaller);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void ReportSuppressions(SuppressionAnalysisContext context)
        {
            foreach (var diagnostic in context.ReportedDiagnostics)
            {
                if (diagnostic.Location.SourceTree is not { } tree)
                {
                    continue;
                }

                var root = tree.GetRoot(context.CancellationToken);
                var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
                var invocation = node.AncestorsAndSelf().OfType<InvocationExpressionSyntax>().FirstOrDefault();
                if (invocation is null)
                {
                    continue;
                }

                var callable = TestableHttpServerCalls.EnclosingCallable(invocation);
                if (callable is null || !TestableHttpServerCalls.IsAsync(callable))
                {
                    context.ReportSuppression(Suppression.Create(SyncCaller, diagnostic));
                }
            }
        }

        #endregion

    }

}
