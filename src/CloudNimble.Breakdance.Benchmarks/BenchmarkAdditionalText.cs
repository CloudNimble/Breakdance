using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CloudNimble.Breakdance.Benchmarks
{

    /// <summary>
    /// An <c>AdditionalFiles</c> item held in memory.
    /// </summary>
    /// <param name="path">The file path the generator sees.</param>
    /// <param name="content">The file's text.</param>
    public sealed class BenchmarkAdditionalText(string path, string content) : AdditionalText
    {

        #region Fields

        private readonly SourceText _text = SourceText.From(content);

        #endregion

        #region Properties

        /// <inheritdoc />
        public override string Path { get; } = path;

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override SourceText GetText(CancellationToken cancellationToken = default) => _text;

        #endregion

    }

}
