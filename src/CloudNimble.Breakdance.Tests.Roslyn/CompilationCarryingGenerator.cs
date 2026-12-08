using System.Linq;
using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that carries the <see cref="Compilation"/> through its pipeline, so it is recomputed on every edit.
    /// </summary>
    public sealed class CompilationCarryingGenerator : IIncrementalGenerator
    {

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var compilation = context.CompilationProvider.Select((value, _) => value).WithTrackingName("Compilation");
            context.RegisterSourceOutput(compilation, (output, value) => output.AddSource("Trees.g.cs", $"// {value.SyntaxTrees.Count()}"));
        }

        #endregion

    }

}
