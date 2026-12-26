using System;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies <see cref="TestableHttpServerSyntaxRewriter"/>.
    /// </summary>
    [TestClass]
    public class TestableHttpServerSyntaxRewriterTests
    {

        #region Public Methods

        /// <summary>
        /// A missing model or helper is rejected.
        /// </summary>
        [TestMethod]
        public async Task Constructor_WhenAnArgumentIsMissing_Throws()
        {
            var (model, _, helper) = await CallersAsync();

            FluentActions.Invoking(() => new TestableHttpServerSyntaxRewriter(null, helper, false)).Should().Throw<ArgumentNullException>();
            FluentActions.Invoking(() => new TestableHttpServerSyntaxRewriter(model, null, false)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// <c>void</c> becomes <c>Task</c>, a value becomes <c>Task&lt;T&gt;</c>, and a task type stays.
        /// </summary>
        [TestMethod]
        public async Task AsyncReturn_WritesTheAsyncReturnType()
        {
            var (model, root, helper) = await ReturnsAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);

            rewriter.AsyncReturn(TestableHttpServerCompilation.Method(root, "Void").ReturnType).ToString().Should().Be("Task");
            rewriter.IntroducedTask.Should().BeTrue();
            rewriter.AsyncReturn(TestableHttpServerCompilation.Method(root, "Number").ReturnType).ToString().Should().Be("Task<int>");
            rewriter.AsyncReturn(TestableHttpServerCompilation.Method(root, "Already").ReturnType).ToString().Should().Be("System.Threading.Tasks.Task");
            rewriter.AsyncReturn(TestableHttpServerCompilation.Method(root, "Value").ReturnType).ToString().Should().Be("System.Threading.Tasks.ValueTask");
        }

        /// <summary>
        /// A missing return type is rejected.
        /// </summary>
        [TestMethod]
        public async Task AsyncReturn_WhenTheReturnTypeIsMissing_Throws()
        {
            var (model, _, helper) = await CallersAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);

            FluentActions.Invoking(() => rewriter.AsyncReturn(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// A call is renamed and awaited, and a call that is already awaited is only renamed.
        /// </summary>
        [TestMethod]
        public void AwaitCall_AwaitsARenamedCall()
        {
            var call = ParseInvocation("GetTestableHttpServer()");
            var awaited = ParseInvocation("await GetTestableHttpServer()");

            TestableHttpServerSyntaxRewriter.AwaitCall(call)!.ToString().Should().Be("await GetTestableHttpServerAsync()");
            TestableHttpServerSyntaxRewriter.AwaitCall(awaited)!.ToString().Should().Be("GetTestableHttpServerAsync()");
        }

        /// <summary>
        /// A call whose expression is not a name is left alone, and a missing call is rejected.
        /// </summary>
        [TestMethod]
        public void AwaitCall_WhenTheCallCannotBeRenamed_ReturnsNullOrThrows()
        {
            var elementAccess = ParseInvocation("funcs[0]()");

            TestableHttpServerSyntaxRewriter.AwaitCall(elementAccess).Should().BeNull();
            FluentActions.Invoking(() => TestableHttpServerSyntaxRewriter.AwaitCall(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// A call inside the helper, including a nested type, is inside the helper.
        /// </summary>
        [TestMethod]
        public async Task IsInsideHelper_WhenTheCallIsInTheHelper_ReturnsTrue()
        {
            var (model, root, helper) = await CallersAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);
            var inside = TestableHttpServerCompilation.InvocationIn(root, "Inside");
            var nested = TestableHttpServerCompilation.InvocationIn(root, "Call");

            rewriter.IsInsideHelper(inside).Should().BeTrue();
            rewriter.IsInsideHelper(nested).Should().BeTrue();
        }

        /// <summary>
        /// A call outside the helper is not inside it, and a missing call is rejected.
        /// </summary>
        [TestMethod]
        public async Task IsInsideHelper_WhenTheCallIsOutsideTheHelper_ReturnsFalseOrThrows()
        {
            var (model, root, helper) = await CallersAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);

            rewriter.IsInsideHelper(TestableHttpServerCompilation.InvocationIn(root, "Sync")).Should().BeFalse();
            FluentActions.Invoking(() => rewriter.IsInsideHelper(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// <c>Task</c> and <c>ValueTask</c>, including the generic forms, are task-like.
        /// </summary>
        [TestMethod]
        public async Task IsTaskLike_WhenTheTypeIsATask_ReturnsTrue()
        {
            var (model, root, _) = await ReturnsAsync();

            TestableHttpServerSyntaxRewriter.IsTaskLike(ReturnType(model, root, "Already")).Should().BeTrue();
            TestableHttpServerSyntaxRewriter.IsTaskLike(ReturnType(model, root, "Generic")).Should().BeTrue();
            TestableHttpServerSyntaxRewriter.IsTaskLike(ReturnType(model, root, "Value")).Should().BeTrue();
            TestableHttpServerSyntaxRewriter.IsTaskLike(ReturnType(model, root, "ValueGeneric")).Should().BeTrue();
        }

        /// <summary>
        /// A non-task type is not task-like, and a missing type is rejected.
        /// </summary>
        [TestMethod]
        public async Task IsTaskLike_WhenTheTypeIsNotATask_ReturnsFalseOrThrows()
        {
            var (model, root, _) = await ReturnsAsync();

            TestableHttpServerSyntaxRewriter.IsTaskLike(ReturnType(model, root, "Number")).Should().BeFalse();
            FluentActions.Invoking(() => TestableHttpServerSyntaxRewriter.IsTaskLike(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// A synchronous overload is a target.
        /// </summary>
        [TestMethod]
        public async Task IsTarget_WhenTheCallIsASyncOverload_ReturnsTrue()
        {
            var (model, root, helper) = await CallersAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);

            rewriter.IsTarget(TestableHttpServerCompilation.InvocationIn(root, "Sync")).Should().BeTrue();
        }

        /// <summary>
        /// The async overload and an unrelated call are not targets, and a missing call is rejected.
        /// </summary>
        [TestMethod]
        public async Task IsTarget_WhenTheCallIsNotASyncOverload_ReturnsFalseOrThrows()
        {
            var (model, root, helper) = await CallersAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);

            rewriter.IsTarget(TestableHttpServerCompilation.InvocationIn(root, "AsyncCall")).Should().BeFalse();
            rewriter.IsTarget(TestableHttpServerCompilation.InvocationIn(root, "Other")).Should().BeFalse();
            FluentActions.Invoking(() => rewriter.IsTarget(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// An identifier, a member access, and a member binding are renamed.
        /// </summary>
        [TestMethod]
        public void Rename_RenamesANamedCall()
        {
            TestableHttpServerSyntaxRewriter.Rename(ParseInvocation("GetTestableHttpServer()"))!.ToString()
                .Should().Be("GetTestableHttpServerAsync()");
            TestableHttpServerSyntaxRewriter.Rename(ParseInvocation("AspNetCoreTestHelpers.GetTestableHttpServer()"))!.ToString()
                .Should().Be("AspNetCoreTestHelpers.GetTestableHttpServerAsync()");
            TestableHttpServerSyntaxRewriter.Rename(ParseInvocation("helpers?.GetTestableHttpServer()"))!.ToString()
                .Should().Be(".GetTestableHttpServerAsync()");
        }

        /// <summary>
        /// A call whose expression is not a name is not renamed, and a missing call is rejected.
        /// </summary>
        [TestMethod]
        public void Rename_WhenTheExpressionIsNotAName_ReturnsNullOrThrows()
        {
            TestableHttpServerSyntaxRewriter.Rename(ParseInvocation("funcs[0]()")).Should().BeNull();
            FluentActions.Invoking(() => TestableHttpServerSyntaxRewriter.Rename(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// The new identifier keeps the original trivia.
        /// </summary>
        [TestMethod]
        public void Renamed_KeepsTheTrivia()
        {
            var identifier = SyntaxFactory.Identifier(SyntaxFactory.TriviaList(SyntaxFactory.Space), "GetTestableHttpServer", SyntaxFactory.TriviaList(SyntaxFactory.Space));

            var renamed = TestableHttpServerSyntaxRewriter.Renamed(identifier);

            renamed.ValueText.Should().Be("GetTestableHttpServerAsync");
            renamed.LeadingTrivia.ToString().Should().Be(" ");
            renamed.TrailingTrivia.ToString().Should().Be(" ");
        }

        /// <summary>
        /// A default token still becomes the async name.
        /// </summary>
        [TestMethod]
        public void Renamed_WhenTheIdentifierIsDefault_WritesTheAsyncName()
        {
            TestableHttpServerSyntaxRewriter.Renamed(default).ValueText.Should().Be("GetTestableHttpServerAsync");
        }

        /// <summary>
        /// A sync method that calls a sync overload should be converted.
        /// </summary>
        [TestMethod]
        public async Task ShouldConvert_WhenTheCallerIsSyncAndCallsTheOverload_ReturnsTrue()
        {
            var (model, root, helper) = await CallersAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);

            rewriter.ShouldConvert(TestableHttpServerCompilation.Method(root, "Sync")).Should().BeTrue();
        }

        /// <summary>
        /// An async caller, a constructor, and a method with no target call are not converted, and a missing node is rejected.
        /// </summary>
        [TestMethod]
        public async Task ShouldConvert_WhenTheCallerShouldStay_ReturnsFalseOrThrows()
        {
            var (model, root, helper) = await CallersAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);
            var constructor = root.DescendantNodes().OfType<ConstructorDeclarationSyntax>().First(node => node.Identifier.ValueText == "Sample");

            rewriter.ShouldConvert(TestableHttpServerCompilation.Method(root, "Already")).Should().BeFalse();
            rewriter.ShouldConvert(constructor).Should().BeFalse();
            rewriter.ShouldConvert(TestableHttpServerCompilation.Method(root, "Other")).Should().BeFalse();
            FluentActions.Invoking(() => rewriter.ShouldConvert(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// The async rewriter rewrites an async caller, and the sync rewriter rewrites a sync caller.
        /// </summary>
        [TestMethod]
        public async Task ShouldRewriteCall_MatchesTheRewriterCallerKind()
        {
            var (model, root, helper) = await CallersAsync();
            var asyncRewriter = new TestableHttpServerSyntaxRewriter(model, helper, true);
            var syncRewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);

            asyncRewriter.ShouldRewriteCall(TestableHttpServerCompilation.InvocationIn(root, "Already")).Should().BeTrue();
            asyncRewriter.ShouldRewriteCall(TestableHttpServerCompilation.InvocationIn(root, "Sync")).Should().BeFalse();
            syncRewriter.ShouldRewriteCall(TestableHttpServerCompilation.InvocationIn(root, "Sync")).Should().BeTrue();
            syncRewriter.ShouldRewriteCall(TestableHttpServerCompilation.InvocationIn(root, "Already")).Should().BeFalse();
        }

        /// <summary>
        /// A call inside the helper or to another method is left alone, and a missing call is rejected.
        /// </summary>
        [TestMethod]
        public async Task ShouldRewriteCall_WhenTheCallIsNotACandidate_ReturnsFalseOrThrows()
        {
            var (model, root, helper) = await CallersAsync();
            var rewriter = new TestableHttpServerSyntaxRewriter(model, helper, false);

            rewriter.ShouldRewriteCall(TestableHttpServerCompilation.InvocationIn(root, "Inside")).Should().BeFalse();
            rewriter.ShouldRewriteCall(TestableHttpServerCompilation.InvocationIn(root, "Other")).Should().BeFalse();
            FluentActions.Invoking(() => rewriter.ShouldRewriteCall(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// <c>async</c> is added at the end of the modifiers.
        /// </summary>
        [TestMethod]
        public void WithAsync_AddsAsync()
        {
            var modifiers = SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PublicKeyword).WithTrailingTrivia(SyntaxFactory.Space));

            var rewritten = TestableHttpServerSyntaxRewriter.WithAsync(modifiers);

            rewritten.Any(SyntaxKind.AsyncKeyword).Should().BeTrue();
            rewritten.Count.Should().Be(2);
        }

        /// <summary>
        /// Modifiers that already have <c>async</c> stay as they are, and an empty list gets <c>async</c>.
        /// </summary>
        [TestMethod]
        public void WithAsync_WhenAsyncIsAlreadyPresent_LeavesTheModifiers()
        {
            var already = SyntaxFactory.TokenList(
                SyntaxFactory.Token(SyntaxKind.PublicKeyword).WithTrailingTrivia(SyntaxFactory.Space),
                SyntaxFactory.Token(SyntaxKind.AsyncKeyword).WithTrailingTrivia(SyntaxFactory.Space));

            TestableHttpServerSyntaxRewriter.WithAsync(already).Should().Equal(already);
            TestableHttpServerSyntaxRewriter.WithAsync(default).Any(SyntaxKind.AsyncKeyword).Should().BeTrue();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Callers that cover the rewriter's decisions.
        /// </summary>
        private static Task<(SemanticModel Model, SyntaxNode Root, INamedTypeSymbol Helper)> CallersAsync() =>
            TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public Sample() { }
                    public async System.Threading.Tasks.Task Already() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    public void Sync() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    public async System.Threading.Tasks.Task AsyncCall() { await AspNetCoreTestHelpers.GetTestableHttpServerAsync(); }
                    public void Other() { OtherCall(); }
                    public void OtherCall() { }
                }
                """);

        /// <summary>
        /// The invocation in <paramref name="expression"/>.
        /// </summary>
        private static InvocationExpressionSyntax ParseInvocation(string expression) =>
            SyntaxFactory.ParseExpression(expression).DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().First();

        /// <summary>
        /// Methods with the return types the rewriter distinguishes.
        /// </summary>
        private static Task<(SemanticModel Model, SyntaxNode Root, INamedTypeSymbol Helper)> ReturnsAsync() =>
            TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public void Void() { }
                    public int Number() => 1;
                    public System.Threading.Tasks.Task Already() => System.Threading.Tasks.Task.CompletedTask;
                    public System.Threading.Tasks.Task<int> Generic() => System.Threading.Tasks.Task.FromResult(1);
                    public System.Threading.Tasks.ValueTask Value() => default;
                    public System.Threading.Tasks.ValueTask<int> ValueGeneric() => new System.Threading.Tasks.ValueTask<int>(1);
                }
                """);

        /// <summary>
        /// The return type of <paramref name="methodName"/>.
        /// </summary>
        private static ITypeSymbol ReturnType(SemanticModel model, SyntaxNode root, string methodName) =>
            model.GetTypeInfo(TestableHttpServerCompilation.Method(root, methodName).ReturnType).Type!;

        #endregion

    }

}
