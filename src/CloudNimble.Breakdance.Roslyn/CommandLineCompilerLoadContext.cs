using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace CloudNimble.Breakdance.Roslyn
{

    /// <summary>
    /// Loads an analyzer or generator assembly the way the command-line compiler does: with the compiler's own Roslyn assemblies,
    /// and without the IDE's. This class cannot be inherited.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>csc</c> ships only <c>Microsoft.CodeAnalysis</c>, <c>Microsoft.CodeAnalysis.CSharp</c> and
    /// <c>Microsoft.CodeAnalysis.VisualBasic</c> (SDK 11.0.100, <c>sdk/&lt;version&gt;/Roslyn/bincore</c>). Every other
    /// <c>Microsoft.CodeAnalysis.*</c> assembly, such as <c>Microsoft.CodeAnalysis.Workspaces</c>, exists only in the IDE, so an
    /// analyzer that touches one works in Visual Studio and fails in <c>dotnet build</c> (RS1038).
    /// </para>
    /// <para>
    /// This context refuses those assemblies by throwing. Returning <see langword="null"/> would not do: the runtime would then
    /// take them from the default context, where the test host has them. The compiler's three assemblies and the framework come
    /// from the default context, so the isolated analyzer and the test share their types. Every other assembly in the analyzer's
    /// folder is loaded here, so a helper assembly the analyzer calls cannot reach Workspaces through the default context either.
    /// </para>
    /// </remarks>
    internal sealed class CommandLineCompilerLoadContext : AssemblyLoadContext
    {

        #region Fields

        /// <summary>
        /// Specifies the prefix of every Roslyn assembly name.
        /// </summary>
        private const string RoslynPrefix = "Microsoft.CodeAnalysis";

        private readonly string _directory;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the names of the assemblies this context refused to load.
        /// </summary>
        /// <value>
        /// The refused assembly names, in the order they were requested.
        /// </value>
        public ConcurrentQueue<string> Refused { get; } = new();

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new, collectible instance of the <see cref="CommandLineCompilerLoadContext"/> class for the specified assembly.
        /// </summary>
        /// <param name="assemblyPath">The path of the analyzer or generator assembly. Its folder supplies the assemblies it depends on.</param>
        public CommandLineCompilerLoadContext(string assemblyPath)
            : base($"Breakdance command-line compiler: {Path.GetFileName(assemblyPath)}", isCollectible: true)
        {
            _directory = Path.GetDirectoryName(assemblyPath);
        }

        #endregion

        #region Private Methods

        /// <inheritdoc />
        protected override Assembly Load(AssemblyName assemblyName)
        {
            var name = assemblyName.Name;
            if (name is RoslynPrefix or RoslynPrefix + ".CSharp" or RoslynPrefix + ".VisualBasic")
            {
                return null;
            }

            if (name.StartsWith(RoslynPrefix + ".", StringComparison.Ordinal))
            {
                Refused.Enqueue(name);
                throw new FileNotFoundException($"'{name}' is not available: the command-line compiler loads only Microsoft.CodeAnalysis, Microsoft.CodeAnalysis.CSharp and Microsoft.CodeAnalysis.VisualBasic.", name);
            }

            // The framework is shared, as it is with the compiler: a second System.Collections.Immutable here would give the
            // analyzer an ImmutableArray type Roslyn does not recognize.
            if (name is "System" or "mscorlib" or "netstandard" || name.StartsWith("System.", StringComparison.Ordinal))
            {
                return null;
            }

            var path = Path.Combine(_directory, name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }

        #endregion

    }

}
