using System.Collections.Immutable;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A code fix exported for C#, whose document extension is missing its leading period, so the IDE never offers it.
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, DocumentKinds = [nameof(TextDocumentKind.AdditionalDocument)], DocumentExtensions = ["txt"])]
    public sealed class MisdeclaredExtensionCodeFix : CodeFixProvider
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds => [WorkspacesAnalyzer.Rule.Id];

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider()
        {
            return WellKnownFixAllProviders.BatchFixer;
        }

        /// <inheritdoc />
        public override Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            return Task.CompletedTask;
        }

        #endregion

    }

}
