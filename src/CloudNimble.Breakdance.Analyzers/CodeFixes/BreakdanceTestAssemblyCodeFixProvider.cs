using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloudNimble.Breakdance.Analyzers.CodeFixes
{

    /// <summary>
    /// Removes the obsolete <c>[BreakdanceTestAssembly]</c> (BREAK7002) from wherever the project adds it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// In one of the project's own C# files, such as <c>AssemblyInfo.cs</c>, the fix removes the attribute from its list, or
    /// the whole <c>[assembly: ...]</c> list when it was the only attribute, and the <c>using</c> directives nothing else in the
    /// file needs. Every way of writing the name is covered: short, with the <c>Attribute</c> suffix, qualified, and through an
    /// alias.
    /// </para>
    /// <para>
    /// When the attribute comes from an <c>&lt;AssemblyAttribute&gt;</c> item, the compiler reports it in the assembly info file
    /// MSBuild generates, and <see cref="BreakdanceTestAssemblyAnalyzer"/> reports it on a source file. For either diagnostic
    /// the fix removes the item from the project file through <see cref="RemoveTestAssemblyItemsCodeAction"/>. It is offered
    /// only when the project file has such an item; an item in an imported file, such as <c>Directory.Build.props</c>, is left
    /// to the developer.
    /// </para>
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BreakdanceTestAssemblyCodeFixProvider))]
    [Shared]
    public sealed class BreakdanceTestAssemblyCodeFixProvider : CodeFixProvider
    {

        #region Fields

        /// <summary>
        /// The id the compiler and <see cref="BreakdanceTestAssemblyAnalyzer"/> report a use of <c>[BreakdanceTestAssembly]</c> with.
        /// </summary>
        public const string DiagnosticId = "BREAK7002";

        /// <summary>
        /// The title of the code fix that removes the attribute from the project file.
        /// </summary>
        public const string ProjectFileTitle = "Remove [BreakdanceTestAssembly] from the project file";

        /// <summary>
        /// The title of the code fix that removes the attribute from a C# file.
        /// </summary>
        public const string SourceTitle = "Remove [BreakdanceTestAssembly]";

        #endregion

        #region Properties

        /// <inheritdoc />
        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(DiagnosticId);

        #endregion

        #region Public Methods

        /// <inheritdoc />
        public override FixAllProvider GetFixAllProvider() => BreakdanceTestAssemblyFixAllProvider.Instance;

        /// <inheritdoc />
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var document = context.Document;
            var root = await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            if (root is null)
            {
                return;
            }

            var isGenerated = GeneratedCode.IsGenerated(root.SyntaxTree, document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GetOptions(root.SyntaxTree));

            foreach (var diagnostic in context.Diagnostics)
            {
                if (!isGenerated
                    && root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true).FirstAncestorOrSelf<AttributeSyntax>() is { Parent: AttributeListSyntax list } attribute
                    && list.Target?.Identifier.IsKind(SyntaxKind.AssemblyKeyword) == true)
                {
                    context.RegisterCodeFix(
                        CodeAction.Create(SourceTitle, cancellationToken => RemoveAsync(document, attribute, cancellationToken), SourceTitle),
                        diagnostic);
                    continue;
                }

                if (HasProjectFileItems(document.Project.FilePath))
                {
                    context.RegisterCodeFix(new RemoveTestAssemblyItemsCodeAction(document.Project.FilePath!), diagnostic);
                }
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Determines whether a project file has an item that adds the attribute.
        /// </summary>
        /// <param name="projectFilePath">The path of the project file, or <see langword="null"/> when the project has none.</param>
        /// <returns>
        /// <see langword="true"/> if the file exists and has such an item; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasProjectFileItems(string? projectFilePath)
        {
            // RS1035 bans file access in analyzers. This is a code fix, which only the IDE runs, and it reads the project file
            // only to decide whether to offer the fix.
#pragma warning disable RS1035 // Do not use APIs banned for analyzers
            if (projectFilePath is null || !File.Exists(projectFilePath))
            {
                return false;
            }

            try
            {
                return TestAssemblyAttributeItems.TryRemove(File.ReadAllText(projectFilePath), out _);
            }
            catch (System.Exception exception) when (exception is IOException or System.Xml.XmlException or System.UnauthorizedAccessException)
            {
                return false;
            }
#pragma warning restore RS1035 // Do not use APIs banned for analyzers
        }

        /// <summary>
        /// Removes every <c>[BreakdanceTestAssembly]</c> in <paramref name="document"/>.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>The changed solution.</returns>
        internal static async Task<Solution> RemoveAllAsync(Document document, CancellationToken cancellationToken)
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            var attributeType = model?.Compilation.GetTypeByMetadataName(TestAssemblyAttributeItems.AttributeTypeName);
            if (root is null || model is null || attributeType is null)
            {
                return document.Project.Solution;
            }

            var attributes = root.DescendantNodes().OfType<AttributeSyntax>()
                .Where(attribute => SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(attribute, cancellationToken).Symbol?.ContainingType,
                    attributeType))
                .ToList();
            if (attributes.Count == 0)
            {
                return document.Project.Solution;
            }

            var removed = new List<SyntaxNode>();
            foreach (var list in attributes.Select(attribute => (AttributeListSyntax)attribute.Parent!).Distinct())
            {
                if (list.Attributes.All(attributes.Contains))
                {
                    removed.Add(list);
                }
                else
                {
                    removed.AddRange(list.Attributes.Where(attributes.Contains));
                }
            }

            var attributeSpans = attributes.Select(attribute => attribute.Span).ToList();
            var remaining = root.DescendantNodes().OfType<SimpleNameSyntax>()
                .Where(name => name.FirstAncestorOrSelf<UsingDirectiveSyntax>() is null
                    && !attributeSpans.Any(span => span.Contains(name.Span)))
                .ToList();
            var deadUsings = root.DescendantNodes().OfType<UsingDirectiveSyntax>()
                .Where(directive => directive.Alias is null
                    && model.GetSymbolInfo(directive.Name!, cancellationToken).Symbol is INamespaceSymbol imported
                    && imported.ToDisplayString() == BreakdanceNames.AssembliesNamespace
                    && !remaining.Any(name => IsFromNamespace(model.GetSymbolInfo(name, cancellationToken), imported)))
                .ToList();
            root = root.RemoveNodes(removed.Concat(deadUsings), SyntaxRemoveOptions.KeepNoTrivia)!;
            return document.WithSyntaxRoot(root).Project.Solution;
        }

        /// <summary>
        /// Asynchronously removes an attribute, and the <c>using</c> directives only it needed, from a document.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <param name="attribute">The <c>[BreakdanceTestAssembly]</c> attribute.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A task object that, when awaited, produces the solution with the changed document.
        /// </returns>
        private static async Task<Solution> RemoveAsync(Document document, AttributeSyntax attribute, CancellationToken cancellationToken)
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (root is null || model is null)
            {
                return document.Project.Solution;
            }

            var list = (AttributeListSyntax)attribute.Parent!;
            var removed = list.Attributes.Count == 1 ? (SyntaxNode)list : attribute;
            var deadUsings = FindDeadUsings(root, model, removed, cancellationToken);

            var annotation = new SyntaxAnnotation();
            if (removed == list)
            {
                // The list's leading trivia can hold the blank lines and comments above it, such as a file header, so it stays;
                // only the indentation directly before the bracket goes, or it would be added to the next line's.
                var leading = list.GetLeadingTrivia();
                var kept = leading.Reverse().SkipWhile(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)).Reverse();
                root = root.ReplaceNode(list, list.WithLeadingTrivia(kept).WithAdditionalAnnotations(annotation));
                root = root.RemoveNode(root.GetAnnotatedNodes(annotation).Single(), SyntaxRemoveOptions.KeepLeadingTrivia)!;
            }
            else
            {
                root = root.RemoveNode(attribute, SyntaxRemoveOptions.KeepNoTrivia)!;
            }

            var usings = root.DescendantNodes().OfType<UsingDirectiveSyntax>()
                .Where(directive => deadUsings.Any(dead => dead.IsEquivalentTo(directive)));
            root = root.RemoveNodes(usings, SyntaxRemoveOptions.KeepNoTrivia)!;

            return document.WithSyntaxRoot(root).Project.Solution;
        }

        /// <summary>
        /// Finds the <c>using</c> directives that nothing but the removed attribute uses.
        /// </summary>
        /// <param name="root">The document's root.</param>
        /// <param name="model">The document's semantic model.</param>
        /// <param name="removed">The attribute, or attribute list, the fix removes.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>The directives to remove: a using of the attribute's namespace, and an alias of the attribute's type.</returns>
        private static IReadOnlyList<UsingDirectiveSyntax> FindDeadUsings(SyntaxNode root, SemanticModel model, SyntaxNode removed, CancellationToken cancellationToken)
        {
            var remaining = root.DescendantNodes()
                .OfType<SimpleNameSyntax>()
                .Where(name => !removed.Span.Contains(name.Span) && name.FirstAncestorOrSelf<UsingDirectiveSyntax>() is null)
                .ToList();

            var dead = new List<UsingDirectiveSyntax>();
            foreach (var directive in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
            {
                if (directive.Name is null || directive.StaticKeyword.IsKind(SyntaxKind.StaticKeyword))
                {
                    continue;
                }

                var target = model.GetSymbolInfo(directive.Name, cancellationToken).Symbol;
                if (directive.Alias is { } alias)
                {
                    var aliasName = alias.Name.Identifier.ValueText;
                    if (target?.ToDisplayString() == TestAssemblyAttributeItems.AttributeTypeName
                        && !remaining.Any(name => name.Identifier.ValueText == aliasName))
                    {
                        dead.Add(directive);
                    }

                    continue;
                }

                if (target is INamespaceSymbol { } imported && imported.ToDisplayString() == BreakdanceNames.AssembliesNamespace
                    && !remaining.Any(name => IsFromNamespace(model.GetSymbolInfo(name, cancellationToken), imported)))
                {
                    dead.Add(directive);
                }
            }

            return dead;
        }

        /// <summary>
        /// Determines whether a name binds to a member of a namespace.
        /// </summary>
        /// <param name="info">The name's symbol information.</param>
        /// <param name="imported">The namespace.</param>
        /// <returns>
        /// <see langword="true"/> if the name's symbol, or any candidate, is declared in <paramref name="imported"/>; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// The namespaces are compared by name. A test project's own generated types (<c>BreakdanceEntryPoint</c>,
        /// <c>BreakdanceForMtp</c>) live in the same namespace as the package's, and when more than one assembly declares a
        /// namespace, the <c>using</c> binds to the compilation's merged namespace, which is a different symbol from the one a
        /// type in either assembly reports as its own.
        /// </remarks>
        private static bool IsFromNamespace(SymbolInfo info, INamespaceSymbol imported)
        {
            var name = imported.ToDisplayString();
            var symbols = info.Symbol is { } symbol ? ImmutableArray.Create(symbol) : info.CandidateSymbols;
            return symbols.Any(candidate => candidate.ContainingNamespace?.ToDisplayString() == name);
        }

        #endregion

    }

}
