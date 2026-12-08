using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that lists the names of the project's additional files, and never reads their text.
    /// </summary>
    public sealed class AdditionalFileNamesGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// The step that reduces each additional file to its name.
        /// </summary>
        public const string NamesStep = "FileNames";

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var names = context.AdditionalTextsProvider.Select((text, _) => Path.GetFileName(text.Path)).WithTrackingName(NamesStep).Collect();
            context.RegisterSourceOutput(names, (output, all) => output.AddSource("FileNames.g.cs", $"// {string.Join(",", all.OrderBy(name => name))}"));
        }

        #endregion

    }

}
