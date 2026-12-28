using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="CompilerIdBatchCodeFix"/>.
    /// </summary>
    [TestClass]
    public class CompilerIdBatchCodeFixTests
    {

        #region Public Methods

        /// <summary>
        /// The <c>Old</c> token is renamed to <c>New</c>.
        /// </summary>
        [TestMethod]
        public async Task RenameAsync_RenamesTheToken()
        {
            var document = Document("class A { void M() { Old(); } void Old() { } }");
            var root = await document.GetSyntaxRootAsync();
            var token = root!.DescendantTokens().First(candidate => candidate.Text == "Old");

            var renamed = await CompilerIdBatchCodeFix.RenameAsync(document, token, CancellationToken.None);

            (await renamed.GetTextAsync()).ToString().Should().Contain("New()");
        }

        /// <summary>
        /// A missing document is rejected.
        /// </summary>
        [TestMethod]
        public async Task RenameAsync_WhenTheDocumentIsMissing_Throws()
        {
            await FluentActions.Awaiting(() => CompilerIdBatchCodeFix.RenameAsync(null, default, CancellationToken.None))
                .Should().ThrowAsync<ArgumentNullException>();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// A document whose source is <paramref name="source"/>.
        /// </summary>
        private static Document Document(string source)
        {
            var workspace = new AdhocWorkspace();
            var project = workspace.AddProject("P", LanguageNames.CSharp);

            return workspace.AddDocument(project.Id, "A.cs", SourceText.From(source));
        }

        #endregion

    }

}
