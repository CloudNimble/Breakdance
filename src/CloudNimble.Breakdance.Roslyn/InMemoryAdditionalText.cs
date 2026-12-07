using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// Represents an additional file, such as a project's <c>AdditionalFiles</c> item, held in memory for a generator test.
    /// This class cannot be inherited.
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
        /// Initializes a new instance of the <see cref="InMemoryAdditionalText"/> class with the specified path and text.
        /// </summary>
        /// <param name="path">The path of the file, as the generator sees it.</param>
        /// <param name="text">The text of the file.</param>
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
