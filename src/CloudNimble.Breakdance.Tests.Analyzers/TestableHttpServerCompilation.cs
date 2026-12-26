using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Builds a compilation that declares the synchronous <c>GetTestableHttpServer</c> overloads.
    /// </summary>
    internal static class TestableHttpServerCompilation
    {

        #region Fields

        /// <summary>
        /// The helper type the analyzer and the code fixes look for.
        /// </summary>
        internal const string Helpers = """
            using CloudNimble.Breakdance.AspNetCore;

            namespace CloudNimble.Breakdance.AspNetCore
            {
                public static class AspNetCoreTestHelpers
                {
                    public static object GetTestableHttpServer() => GetTestableHttpServer(null);
                    public static object GetTestableHttpServer(System.Action<object> registration) => null;
                    public static System.Threading.Tasks.Task<object> GetTestableHttpServerAsync() => System.Threading.Tasks.Task.FromResult<object>(null);
                    public static System.Threading.Tasks.Task<object> GetTestableHttpServerAsync(System.Action<object> registration) => System.Threading.Tasks.Task.FromResult<object>(null);
                    public static void Inside() { GetTestableHttpServer(); }
                    public class Nested
                    {
                        public void Call() { GetTestableHttpServer(); }
                    }
                }
            }

            """;

        #endregion

        #region Internal Methods

        /// <summary>
        /// A document whose source is <paramref name="source"/>.
        /// </summary>
        /// <param name="source">The C# source.</param>
        /// <returns>The document.</returns>
        internal static Document Document(string source)
        {
            ArgumentNullException.ThrowIfNull(source);

            var workspace = new AdhocWorkspace();
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
                .Where(path => Path.GetDirectoryName(path) == runtime)
                .Select(path => MetadataReference.CreateFromFile(path));
            var project = workspace.AddProject(ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Create(),
                "Consumer",
                "Consumer",
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                metadataReferences: references));

            return workspace.AddDocument(project.Id, "Servers.cs", SourceText.From(source));
        }

        /// <summary>
        /// A document with no metadata references.
        /// </summary>
        /// <param name="source">The C# source.</param>
        /// <returns>The document.</returns>
        internal static Document DocumentWithoutReferences(string source)
        {
            ArgumentNullException.ThrowIfNull(source);

            var workspace = new AdhocWorkspace();
            var project = workspace.AddProject("Empty", LanguageNames.CSharp);

            return workspace.AddDocument(project.Id, "Empty.cs", SourceText.From(source));
        }

        /// <summary>
        /// The first invocation inside the method named <paramref name="methodName"/>.
        /// </summary>
        /// <param name="root">The syntax root.</param>
        /// <param name="methodName">The method that contains the call.</param>
        /// <returns>The invocation.</returns>
        internal static InvocationExpressionSyntax InvocationIn(SyntaxNode root, string methodName)
        {
            ArgumentNullException.ThrowIfNull(root);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);

            return Method(root, methodName).DescendantNodes().OfType<InvocationExpressionSyntax>().First();
        }

        /// <summary>
        /// The method named <paramref name="methodName"/>.
        /// </summary>
        /// <param name="root">The syntax root.</param>
        /// <param name="methodName">The method name.</param>
        /// <returns>The method.</returns>
        internal static MethodDeclarationSyntax Method(SyntaxNode root, string methodName)
        {
            ArgumentNullException.ThrowIfNull(root);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);

            return root.DescendantNodes().OfType<MethodDeclarationSyntax>().First(method => method.Identifier.ValueText == methodName);
        }

        /// <summary>
        /// The semantic model, root, and helper type for <paramref name="source"/> plus the helper stubs.
        /// </summary>
        /// <param name="source">The caller source.</param>
        /// <returns>The model, the root, and the helper type.</returns>
        internal static async Task<(SemanticModel Model, SyntaxNode Root, INamedTypeSymbol Helper)> ModelAsync(string source)
        {
            ArgumentNullException.ThrowIfNull(source);

            var document = Document(Helpers + source);
            var root = await document.GetSyntaxRootAsync(CancellationToken.None).ConfigureAwait(false);
            var model = await document.GetSemanticModelAsync(CancellationToken.None).ConfigureAwait(false);
            var helper = model!.Compilation.GetTypeByMetadataName(TestableHttpServerCalls.HelperMetadataName);

            return (model, root!, helper!);
        }

        /// <summary>
        /// The text of <paramref name="document"/>.
        /// </summary>
        /// <param name="document">The document.</param>
        /// <returns>The source text.</returns>
        internal static async Task<string> TextAsync(Document document)
        {
            ArgumentNullException.ThrowIfNull(document);

            return (await document.GetTextAsync(CancellationToken.None).ConfigureAwait(false)).ToString();
        }

        #endregion

    }

}
