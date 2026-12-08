using CloudNimble.Breakdance.DotHttp.Models;

namespace CloudNimble.Breakdance.DotHttp
{

    /// <summary>
    /// Tracks the position of the parser in a .http file and the file model being built. This class cannot be inherited.
    /// </summary>
    internal sealed class ParseContext
    {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="ParseContext"/> class.
        /// </summary>
        /// <param name="file">The file model that the parser fills in.</param>
        /// <param name="lines">An array that contains the lines of the .http file.</param>
        public ParseContext(DotHttpFile file, string[] lines)
        {
            File = file;
            Lines = lines;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the file model that the parser fills in.
        /// </summary>
        /// <value>
        /// The file model passed to the constructor.
        /// </value>
        public DotHttpFile File { get; }

        /// <summary>
        /// Gets or sets the index of the line being parsed.
        /// </summary>
        /// <value>
        /// The zero-based index into <see cref="Lines"/>.
        /// </value>
        public int LineIndex { get; set; }

        /// <summary>
        /// Gets the number of the line being parsed, for error reporting.
        /// </summary>
        /// <value>
        /// The one-based line number.
        /// </value>
        public int LineNumber => LineIndex + 1;

        /// <summary>
        /// Gets the lines being parsed.
        /// </summary>
        /// <value>
        /// An array that contains the lines of the .http file.
        /// </value>
        public string[] Lines { get; }

        #endregion

    }

}
