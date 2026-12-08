using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// A generator that lists the names of the classes in the compilation, keeping only strings in its pipeline.
    /// </summary>
    public sealed class ClassNamesGenerator : IIncrementalGenerator
    {

        #region Fields

        /// <summary>
        /// The tracking name of the step that joins the class names.
        /// </summary>
        public const string NamesStep = "Names";

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var names = context.SyntaxProvider
                .CreateSyntaxProvider((node, _) => node is ClassDeclarationSyntax, (syntax, _) => ((ClassDeclarationSyntax)syntax.Node).Identifier.ValueText)
                .Collect()
                .Select((all, _) => string.Join(",", all.OrderBy(name => name)))
                .WithTrackingName(NamesStep);

            context.RegisterSourceOutput(names, (output, text) => output.AddSource("Names.g.cs", $"// {text}"));
        }

        #endregion

    }

}
