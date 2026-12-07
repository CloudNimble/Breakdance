using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Reports a project file that adds the obsolete <c>[BreakdanceTestAssembly]</c> (BREAK7002).
    /// </summary>
    /// <remarks>
    /// <para>
    /// An <c>&lt;AssemblyAttribute&gt;</c> item becomes an <c>[assembly: ...]</c> line in the assembly info file MSBuild generates
    /// under <c>obj</c>. The compiler fails the build there with the attribute's own BREAK7002, but that file is rewritten on
    /// every build and no fix can be applied to it. This analyzer finds the attribute through the assembly's attributes, and
    /// when it was applied in a generated file, reports BREAK7002 once on <see cref="GeneratedCode.FindAnchor"/>'s file, where
    /// the code fix removes the item from the project file. Its diagnostic appears in the IDE: the command-line compiler runs no
    /// analyzers on a compilation that already has errors, so a command-line build shows only the compiler's BREAK7002, whose
    /// message names the item.
    /// </para>
    /// <para>
    /// An attribute written in the project's own C# file, such as <c>AssemblyInfo.cs</c>, is left to the compiler's BREAK7002,
    /// which is already reported on the attribute, so it is not reported twice.
    /// </para>
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BreakdanceTestAssemblyAnalyzer : DiagnosticAnalyzer
    {

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(BreakdanceDiagnostics.TestAssemblyAttributeInProjectFile);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            context.RegisterCompilationStartAction(static start =>
            {
                var options = start.Options.AnalyzerConfigOptionsProvider;
                var addedByProjectFile = start.Compilation.Assembly.GetAttributes()
                    .Any(attribute => attribute.AttributeClass?.ToDisplayString() == TestAssemblyAttributeItems.AttributeTypeName
                        && attribute.ApplicationSyntaxReference?.SyntaxTree is { } tree
                        && GeneratedCode.IsGenerated(tree, options.GetOptions(tree)));
                if (!addedByProjectFile)
                {
                    return;
                }

                var anchor = GeneratedCode.FindAnchor(start.Compilation, options);
                if (anchor is null)
                {
                    return;
                }

                start.RegisterSyntaxTreeAction(treeContext =>
                {
                    if (treeContext.Tree != anchor)
                    {
                        return;
                    }

                    treeContext.ReportDiagnostic(Diagnostic.Create(
                        BreakdanceDiagnostics.TestAssemblyAttributeInProjectFile,
                        GeneratedCode.GetAnchorLocation(treeContext.Tree, treeContext.CancellationToken)));
                });
            });
        }

        #endregion

    }

}
