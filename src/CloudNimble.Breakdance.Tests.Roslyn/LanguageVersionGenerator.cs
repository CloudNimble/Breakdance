using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that writes the C# version of the compilation's parse options into <c>Version.g.cs</c>.
    /// </summary>
    public sealed class LanguageVersionGenerator : IIncrementalGenerator
    {

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var version = context.ParseOptionsProvider.Select((options, _) => ((CSharpParseOptions)options).LanguageVersion.ToDisplayString());
            context.RegisterSourceOutput(version, (output, text) => output.AddSource("Version.g.cs", $"// {text}"));
        }

        #endregion

    }

}
