using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// An additional file, such as an <c>AdditionalFiles</c> item in a project, held in memory for a generator test.
    /// </summary>
    /// <remarks>
    /// A generator's <c>AdditionalTextsProvider</c> treats a file as unchanged only while the driver keeps the same instance, so
    /// <see cref="BreakdanceRoslynTestBase.VerifyGeneratorCaching"/> replaces an instance only when the file's text changes.
    /// </remarks>
    internal sealed class InMemoryAdditionalText : AdditionalText
    {

        #region Fields

        private readonly SourceText _text;

        #endregion

        #region Properties

        /// <inheritdoc />
        public override string Path { get; }

        #endregion

        #region Constructors

        /// <summary>
        /// Creates an additional file.
        /// </summary>
        /// <param name="path">The file's path, as the generator sees it.</param>
        /// <param name="text">The file's text.</param>
        public InMemoryAdditionalText(string path, string text)
        {
            Path = path;
            _text = SourceText.From(text);
        }

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override SourceText GetText(CancellationToken cancellationToken = default)
        {
            return _text;
        }

        #endregion

    }

}
