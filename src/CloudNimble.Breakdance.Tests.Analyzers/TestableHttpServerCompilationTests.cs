using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies <see cref="TestableHttpServerCompilation"/>.
    /// </summary>
    [TestClass]
    public class TestableHttpServerCompilationTests
    {

        #region Public Methods

        /// <summary>
        /// A document compiles with the runtime references, and the helper type is found.
        /// </summary>
        [TestMethod]
        public async Task Document_CreatesADocumentThatFindsTheHelper()
        {
            var (model, root, helper) = await TestableHttpServerCompilation.ModelAsync("public class Sample { }");

            helper.Name.Should().Be("AspNetCoreTestHelpers");
            root.Should().NotBeNull();
            model.Compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
                .Should().BeEmpty();
        }

        /// <summary>
        /// A missing source is rejected.
        /// </summary>
        [TestMethod]
        public void Document_WhenTheSourceIsMissing_Throws()
        {
            FluentActions.Invoking(() => TestableHttpServerCompilation.Document(null)).Should().Throw<ArgumentNullException>();
            FluentActions.Invoking(() => TestableHttpServerCompilation.DocumentWithoutReferences(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// A document with no references does not declare <c>Task</c>.
        /// </summary>
        [TestMethod]
        public async Task DocumentWithoutReferences_HasNoTaskType()
        {
            var document = TestableHttpServerCompilation.DocumentWithoutReferences("public class Sample { }");
            var model = await document.GetSemanticModelAsync();

            model!.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task").Should().BeNull();
        }

        /// <summary>
        /// The named method and its first call are found.
        /// </summary>
        [TestMethod]
        public async Task Method_FindsTheNamedMethodAndItsCall()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public void Target() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                }
                """);

            TestableHttpServerCompilation.Method(root, "Target").Identifier.ValueText.Should().Be("Target");
            TestableHttpServerCompilation.InvocationIn(root, "Target").ToString().Should().Contain("GetTestableHttpServer");
        }

        /// <summary>
        /// A missing root or name is rejected.
        /// </summary>
        [TestMethod]
        public async Task Method_WhenAnArgumentIsMissing_Throws()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("public class Sample { public void Target() { } }");

            FluentActions.Invoking(() => TestableHttpServerCompilation.Method(null, "Target")).Should().Throw<ArgumentNullException>();
            FluentActions.Invoking(() => TestableHttpServerCompilation.Method(root, " ")).Should().Throw<ArgumentException>();
            FluentActions.Invoking(() => TestableHttpServerCompilation.InvocationIn(root, null)).Should().Throw<ArgumentException>();
        }

        /// <summary>
        /// The document text is returned, and a missing document is rejected.
        /// </summary>
        [TestMethod]
        public async Task TextAsync_ReturnsTheSourceOrThrows()
        {
            var document = TestableHttpServerCompilation.Document("public class Sample { }");

            (await TestableHttpServerCompilation.TextAsync(document)).Should().Be("public class Sample { }");
            await FluentActions.Awaiting(() => TestableHttpServerCompilation.TextAsync(null)).Should().ThrowAsync<ArgumentNullException>();
            await FluentActions.Awaiting(() => TestableHttpServerCompilation.ModelAsync(null)).Should().ThrowAsync<ArgumentNullException>();
        }

        #endregion

    }

}
