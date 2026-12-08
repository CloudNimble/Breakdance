using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that copies the text of each additional file into a comment, so an edit to a file's text changes its output.
    /// </summary>
    public sealed class AdditionalFileContentsGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// The step that reads each additional file's text.
        /// </summary>
        public const string ContentsStep = "FileContents";

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var contents = context.AdditionalTextsProvider.Select((text, cancellationToken) => text.GetText(cancellationToken)?.ToString() ?? string.Empty).WithTrackingName(ContentsStep).Collect();
            context.RegisterSourceOutput(contents, (output, all) => output.AddSource("FileContents.g.cs", $"// {string.Join(",", all)}"));
        }

        #endregion

    }

}
