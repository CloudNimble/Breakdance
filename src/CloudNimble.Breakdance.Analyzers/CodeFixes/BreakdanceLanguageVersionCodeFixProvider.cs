using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Sets the project's C# version to Breakdance's minimum (BREAK0400).
    /// </summary>
    /// <remarks>
    /// The fix changes the project's parse options, the way Roslyn's own "Upgrade this project" fix does; the host writes the
    /// new <c>LangVersion</c> to the project file. It only raises the version, so a project already at or above the minimum is
    /// never offered it.
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceLanguageVersionCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceLanguageVersionCodeFixProvider : CodeFixProvider
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(BreakdanceDiagnostics.LanguageVersionTooLow.Id);

        /// <summary>
        /// Gets the title of the code fix.
        /// </summary>
        public static string Title { get; } = $"Set LangVersion to {BreakdanceLanguageVersionAnalyzer.MinimumLanguageVersion}";

        #endregion

        #region Public Methods

        /// <inheritdoc />
        /// <remarks>
        /// The diagnostic is reported once per project, so there is nothing to fix all of.
        /// </remarks>
        public override FixAllProvider? GetFixAllProvider() => null;

        /// <inheritdoc />
        public override Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var project = context.Document.Project;
            if (project.ParseOptions is not CSharpParseOptions parseOptions || parseOptions.LanguageVersion >= BreakdanceLanguageVersionAnalyzer.Minimum)
            {
                return Task.CompletedTask;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    Title,
                    _ => Task.FromResult(project.Solution.WithProjectParseOptions(project.Id, parseOptions.WithLanguageVersion(BreakdanceLanguageVersionAnalyzer.Minimum))),
                    nameof(BreakdanceLanguageVersionCodeFixProvider)),
                context.Diagnostics);

            return Task.CompletedTask;
        }

        #endregion

    }

}
