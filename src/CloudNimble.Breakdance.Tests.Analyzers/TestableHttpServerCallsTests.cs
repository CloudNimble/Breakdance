using System;
using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies <see cref="TestableHttpServerCalls"/>.
    /// </summary>
    [TestClass]
    public class TestableHttpServerCallsTests
    {

        #region Public Methods

        /// <summary>
        /// A method, a local function, and a lambda can be made async.
        /// </summary>
        [TestMethod]
        public async Task CanMakeAsync_WhenTheNodeIsACallable_ReturnsTrue()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public void Method() { System.Func<int> lambda = () => 1; int Local() => 2; }
                }
                """);
            var method = TestableHttpServerCompilation.Method(root, "Method");
            var local = method.DescendantNodes().OfType<LocalFunctionStatementSyntax>().Should().ContainSingle().Subject;
            var lambda = method.DescendantNodes().OfType<ParenthesizedLambdaExpressionSyntax>().Should().ContainSingle().Subject;

            TestableHttpServerCalls.CanMakeAsync(method).Should().BeTrue();
            TestableHttpServerCalls.CanMakeAsync(local).Should().BeTrue();
            TestableHttpServerCalls.CanMakeAsync(lambda).Should().BeTrue();
        }

        /// <summary>
        /// A constructor cannot be made async, and a missing node is rejected.
        /// </summary>
        [TestMethod]
        public async Task CanMakeAsync_WhenTheNodeCannotBeAsync_ReturnsFalseOrThrows()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public Sample() { }
                }
                """);
            var constructor = root.DescendantNodes().OfType<ConstructorDeclarationSyntax>().Should().ContainSingle().Subject;

            TestableHttpServerCalls.CanMakeAsync(constructor).Should().BeFalse();
            FluentActions.Invoking(() => TestableHttpServerCalls.CanMakeAsync(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// The caller name is the method, the local function, or <c>lambda</c>.
        /// </summary>
        [TestMethod]
        public async Task CallerName_NamesTheEnclosingCallable()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public void Method()
                    {
                        AspNetCoreTestHelpers.GetTestableHttpServer();
                        int Local() { AspNetCoreTestHelpers.GetTestableHttpServer(); return 1; }
                        System.Action lambda = () => AspNetCoreTestHelpers.GetTestableHttpServer();
                    }
                }
                """);
            var method = TestableHttpServerCompilation.Method(root, "Method");
            var calls = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(call => call.ToString().Contains("GetTestableHttpServer")).ToList();

            TestableHttpServerCalls.CallerName(calls[0]).Should().Be("Method");
            TestableHttpServerCalls.CallerName(calls[1]).Should().Be("Local");
            TestableHttpServerCalls.CallerName(calls[2]).Should().Be("lambda");
        }

        /// <summary>
        /// A call with no callable is named <c>This call</c>, and a missing node is rejected.
        /// </summary>
        [TestMethod]
        public async Task CallerName_WhenThereIsNoCallable_ReturnsThisCallOrThrows()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public object Field = AspNetCoreTestHelpers.GetTestableHttpServer();
                }
                """);
            var field = root.DescendantNodes().OfType<FieldDeclarationSyntax>().Should().ContainSingle().Subject;
            var call = field.DescendantNodes().OfType<InvocationExpressionSyntax>().Should().ContainSingle().Subject;

            TestableHttpServerCalls.CallerName(call).Should().Be("This call");
            FluentActions.Invoking(() => TestableHttpServerCalls.CallerName(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// The enclosing callable is the method, the constructor, or the accessor.
        /// </summary>
        [TestMethod]
        public async Task EnclosingCallable_FindsTheNearestCallable()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public Sample() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                    public object Property { get { return AspNetCoreTestHelpers.GetTestableHttpServer(); } }
                    public void Method() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                }
                """);
            var sample = root.DescendantNodes().OfType<ClassDeclarationSyntax>().First(type => type.Identifier.ValueText == "Sample");
            var calls = sample.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(node => node.ToString().Contains("GetTestableHttpServer")).ToList();

            TestableHttpServerCalls.EnclosingCallable(calls[0]).Should().BeOfType<ConstructorDeclarationSyntax>();
            TestableHttpServerCalls.EnclosingCallable(calls[1]).Should().BeOfType<AccessorDeclarationSyntax>();
            TestableHttpServerCalls.EnclosingCallable(calls[2]).Should().BeOfType<MethodDeclarationSyntax>();
        }

        /// <summary>
        /// A field initializer has no callable, and a missing node is rejected.
        /// </summary>
        [TestMethod]
        public async Task EnclosingCallable_WhenThereIsNoCallable_ReturnsNullOrThrows()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public object Field = AspNetCoreTestHelpers.GetTestableHttpServer();
                }
                """);
            var field = root.DescendantNodes().OfType<FieldDeclarationSyntax>().Should().ContainSingle().Subject;
            var call = field.DescendantNodes().OfType<InvocationExpressionSyntax>().Should().ContainSingle().Subject;

            TestableHttpServerCalls.EnclosingCallable(call).Should().BeNull();
            FluentActions.Invoking(() => TestableHttpServerCalls.EnclosingCallable(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// An async method, local function, and lambda are async.
        /// </summary>
        [TestMethod]
        public async Task IsAsync_WhenTheCallableIsAsync_ReturnsTrue()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public async System.Threading.Tasks.Task Method()
                    {
                        async System.Threading.Tasks.Task Local() => await System.Threading.Tasks.Task.CompletedTask;
                        System.Func<System.Threading.Tasks.Task> lambda = async () => await System.Threading.Tasks.Task.CompletedTask;
                    }
                }
                """);
            var method = TestableHttpServerCompilation.Method(root, "Method");
            var local = method.DescendantNodes().OfType<LocalFunctionStatementSyntax>().Should().ContainSingle().Subject;
            var lambda = method.DescendantNodes().OfType<ParenthesizedLambdaExpressionSyntax>().Should().ContainSingle().Subject;

            TestableHttpServerCalls.IsAsync(method).Should().BeTrue();
            TestableHttpServerCalls.IsAsync(local).Should().BeTrue();
            TestableHttpServerCalls.IsAsync(lambda).Should().BeTrue();
        }

        /// <summary>
        /// A synchronous method is not async, and a missing node is rejected.
        /// </summary>
        [TestMethod]
        public async Task IsAsync_WhenTheCallableIsNotAsync_ReturnsFalseOrThrows()
        {
            var (_, root, _) = await TestableHttpServerCompilation.ModelAsync("public class Sample { public void Method() { } }");

            TestableHttpServerCalls.IsAsync(TestableHttpServerCompilation.Method(root, "Method")).Should().BeFalse();
            FluentActions.Invoking(() => TestableHttpServerCalls.IsAsync(null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// A synchronous overload on the helper type is a sync overload.
        /// </summary>
        [TestMethod]
        public async Task IsSyncOverload_WhenTheSymbolIsASyncOverload_ReturnsTrue()
        {
            var (model, root, helper) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public void Method() { AspNetCoreTestHelpers.GetTestableHttpServer(); }
                }
                """);
            var symbol = (IMethodSymbol)model.GetSymbolInfo(TestableHttpServerCompilation.InvocationIn(root, "Method")).Symbol!;

            TestableHttpServerCalls.IsSyncOverload(symbol, helper).Should().BeTrue();
        }

        /// <summary>
        /// The async overload, a missing helper, and a missing symbol are not a match.
        /// </summary>
        [TestMethod]
        public async Task IsSyncOverload_WhenTheSymbolIsNotASyncOverload_ReturnsFalseOrThrows()
        {
            var (model, root, helper) = await TestableHttpServerCompilation.ModelAsync("""
                public class Sample
                {
                    public async System.Threading.Tasks.Task Method() { await AspNetCoreTestHelpers.GetTestableHttpServerAsync(); }
                }
                """);
            var symbol = (IMethodSymbol)model.GetSymbolInfo(TestableHttpServerCompilation.InvocationIn(root, "Method")).Symbol!;

            TestableHttpServerCalls.IsSyncOverload(symbol, helper).Should().BeFalse();
            TestableHttpServerCalls.IsSyncOverload(symbol, null).Should().BeFalse();
            FluentActions.Invoking(() => TestableHttpServerCalls.IsSyncOverload(null, helper)).Should().Throw<ArgumentNullException>();
        }

        #endregion

    }

}
