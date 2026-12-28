using System;
using System.Threading;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies <see cref="TestableHttpServerRewriter"/>.
    /// </summary>
    [TestClass]
    public class TestableHttpServerRewriterTests
    {

        #region Public Methods

        /// <summary>
        /// An already-async caller awaits the async helper, and a sync caller is left alone.
        /// </summary>
        [TestMethod]
        public async Task FixAsyncCallersAsync_AwaitsTheCallInAnAsyncCaller()
        {
            var document = TestableHttpServerCompilation.Document(TestableHttpServerCompilation.Helpers + """
                public class Sample
                {
                    public async System.Threading.Tasks.Task Already() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    public void Sync() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                }
                """);

            var fixedDocument = await TestableHttpServerRewriter.FixAsyncCallersAsync(document, CancellationToken.None);
            var text = await TestableHttpServerCompilation.TextAsync(fixedDocument);

            text.Should().Contain("await AspNetCoreTestHelpers.GetTestableHttpServerAsync()");
            text.Should().Contain("public void Sync() { AspNetCoreTestHelpers.GetTestableHttpServer(); }");
        }

        /// <summary>
        /// A missing document is rejected.
        /// </summary>
        [TestMethod]
        public async Task FixAsyncCallersAsync_WhenTheDocumentIsMissing_Throws()
        {
            await FluentActions.Awaiting(() => TestableHttpServerRewriter.FixAsyncCallersAsync(null, CancellationToken.None))
                .Should().ThrowAsync<ArgumentNullException>();
        }

        /// <summary>
        /// A sync caller becomes async and awaits the helper.
        /// </summary>
        [TestMethod]
        public async Task FixSyncCallersAsync_MakesTheCallerAsync()
        {
            var document = TestableHttpServerCompilation.Document(TestableHttpServerCompilation.Helpers + """
                public class Sample
                {
                    public void Sync() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    public async System.Threading.Tasks.Task Already() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                }
                """);

            var fixedDocument = await TestableHttpServerRewriter.FixSyncCallersAsync(document, CancellationToken.None);
            var text = await TestableHttpServerCompilation.TextAsync(fixedDocument);

            text.Should().Contain("public async Task Sync()");
            text.Should().Contain("await AspNetCoreTestHelpers.GetTestableHttpServerAsync()");
            text.Should().Contain("public async System.Threading.Tasks.Task Already() { AspNetCoreTestHelpers.GetTestableHttpServer(); }");
        }

        /// <summary>
        /// A missing document is rejected.
        /// </summary>
        [TestMethod]
        public async Task FixSyncCallersAsync_WhenTheDocumentIsMissing_Throws()
        {
            await FluentActions.Awaiting(() => TestableHttpServerRewriter.FixSyncCallersAsync(null, CancellationToken.None))
                .Should().ThrowAsync<ArgumentNullException>();
        }

        /// <summary>
        /// The rewrite adds a using when <c>Task</c> is not in scope, and leaves a document with no helper unchanged.
        /// </summary>
        [TestMethod]
        public async Task FixAsync_RewritesTheChosenCallerKind()
        {
            var withHelper = TestableHttpServerCompilation.Document(TestableHttpServerCompilation.Helpers + """
                public class Sample
                {
                    public int Sync() { AspNetCoreTestHelpers.GetTestableHttpServer(); return 1; }
                }
                """);
            var alreadyImported = TestableHttpServerCompilation.Document("using System.Threading.Tasks;" + TestableHttpServerCompilation.Helpers + """
                public class Sample
                {
                    public void Sync() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                }
                """);
            var withoutHelper = TestableHttpServerCompilation.Document("public class Sample { public void M() { } }");

            var rewritten = await TestableHttpServerCompilation.TextAsync(
                await TestableHttpServerRewriter.FixAsync(withHelper, asyncCallers: false, CancellationToken.None));
            var imported = await TestableHttpServerCompilation.TextAsync(
                await TestableHttpServerRewriter.FixAsync(alreadyImported, asyncCallers: false, CancellationToken.None));
            var unchanged = await TestableHttpServerCompilation.TextAsync(
                await TestableHttpServerRewriter.FixAsync(withoutHelper, asyncCallers: false, CancellationToken.None));

            rewritten.Should().Contain("using System.Threading.Tasks;");
            rewritten.Split("using System.Threading.Tasks;").Length.Should().Be(2);
            rewritten.Should().Contain("public async Task<int> Sync()");
            imported.Split("using System.Threading.Tasks;").Length.Should().Be(2);
            unchanged.Should().Be("public class Sample { public void M() { } }");
        }

        /// <summary>
        /// A missing document is rejected, and a cancelled rewrite stops.
        /// </summary>
        [TestMethod]
        public async Task FixAsync_WhenTheDocumentIsMissingOrCancelled_Throws()
        {
            var document = TestableHttpServerCompilation.Document("public class Sample { }");
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            await FluentActions.Awaiting(() => TestableHttpServerRewriter.FixAsync(null, true, CancellationToken.None))
                .Should().ThrowAsync<ArgumentNullException>();
            await FluentActions.Awaiting(() => TestableHttpServerRewriter.FixAsync(document, true, cancelled.Token))
                .Should().ThrowAsync<OperationCanceledException>();
        }

        /// <summary>
        /// A using or a global using puts <c>Task</c> in scope.
        /// </summary>
        [TestMethod]
        public async Task TaskIsInScope_WhenTaskIsImported_ReturnsTrue()
        {
            var imported = TestableHttpServerCompilation.Document("using System.Threading.Tasks; public class Sample { }");
            var global = TestableHttpServerCompilation.Document("global using System.Threading.Tasks; public class Sample { }");
            var usingModel = await imported.GetSemanticModelAsync();
            var globalModel = await global.GetSemanticModelAsync();

            TestableHttpServerRewriter.TaskIsInScope(usingModel!).Should().BeTrue();

            TestableHttpServerRewriter.TaskIsInScope(globalModel!).Should().BeTrue();
        }

        /// <summary>
        /// Without the import, or without the type, <c>Task</c> is not in scope, and a missing model is rejected.
        /// </summary>
        [TestMethod]
        public async Task TaskIsInScope_WhenTaskIsNotImported_ReturnsFalseOrThrows()
        {
            var document = TestableHttpServerCompilation.Document("public class Sample { }");
            var model = await document.GetSemanticModelAsync();
            var empty = TestableHttpServerCompilation.DocumentWithoutReferences("public class Sample { }");
            var emptyModel = await empty.GetSemanticModelAsync();

            TestableHttpServerRewriter.TaskIsInScope(model!).Should().BeFalse();
            TestableHttpServerRewriter.TaskIsInScope(emptyModel!).Should().BeFalse();
            FluentActions.Invoking(() => TestableHttpServerRewriter.TaskIsInScope(null)).Should().Throw<ArgumentNullException>();
        }

        #endregion

    }

}
