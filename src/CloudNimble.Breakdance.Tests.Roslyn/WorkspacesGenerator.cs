using Microsoft.CodeAnalysis;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that touches a Microsoft.CodeAnalysis.Workspaces type when it runs, which works in the IDE and fails in the
    /// command-line compiler.
    /// </summary>
    public sealed class WorkspacesGenerator : IIncrementalGenerator
    {

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // Compiling this callback loads Microsoft.CodeAnalysis.Workspaces.
            context.RegisterSourceOutput(context.CompilationProvider, (output, _) => output.AddSource("Workspaces.g.cs", $"// {typeof(Workspace).Name}"));
        }

        #endregion

    }

}
