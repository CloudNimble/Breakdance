using System;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using CloudNimble.Breakdance.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Builds the sources and the second project for a Fix All code-fix test.
    /// </summary>
    internal static class CodeFixFixAllSources
    {

        #region Fields

        /// <summary>
        /// Stub types the Headless analyzers look for.
        /// </summary>
        internal const string HeadlessStubs = """
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            namespace CloudNimble.Breakdance.AspNetCore.Headless
            {
                public class AspNetCoreHeadlessBreakdanceTestBase : CloudNimble.Breakdance.Assemblies.BreakdanceTestBase { }
            }
            namespace CloudNimble.Breakdance.Blazor.Headless
            {
                public enum InteractiveMode { Server = 0, WebAssembly = 1, Auto = 2 }
                public class CircuitAssertions
                {
                    public CircuitAssertions ShouldHaveOpened() => this;
                    public CircuitAssertions ShouldHaveHandledEvents() => this;
                }
                public class BlazorHeadlessBreakdanceTestBase : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    public InteractiveMode Mode { get; set; }
                    public CircuitAssertions Circuit { get; } = new CircuitAssertions();
                    public void UseClientAssembly<TClient>() { }
                    public void UseClientAssembly<TClient>(InteractiveMode mode) { }
                }
                public class BlazorHeadlessBreakdanceTestBase<TRoot> : BlazorHeadlessBreakdanceTestBase { }
            }
            public class App { }
            public class Client { }
            """;

        /// <summary>
        /// A file with no diagnostic, used to show that an untouched file stays untouched.
        /// </summary>
        internal const string Quiet = "public class Quiet { }";

        #endregion

        #region Internal Methods

        /// <summary>
        /// Adds the Headless stub types to the test project.
        /// </summary>
        /// <typeparam name="TCodeFix">The code fix under test.</typeparam>
        /// <param name="test">The test to add the stubs to.</param>
        internal static void AddHeadlessSources<TCodeFix>(BreakdanceCodeFixTest<BreakdanceBlazorUsageAnalyzer, TCodeFix> test)
            where TCodeFix : Microsoft.CodeAnalysis.CodeFixes.CodeFixProvider, new()
        {
            ArgumentNullException.ThrowIfNull(test);
            test.TestState.Sources.Add(HeadlessStubs);
            test.FixedState.Sources.Add(HeadlessStubs);
        }

        /// <summary>
        /// Adds the second file, the quiet file, and the second project.
        /// </summary>
        /// <typeparam name="TAnalyzer">The analyzer that reports the diagnostics.</typeparam>
        /// <typeparam name="TCodeFix">The code fix under test.</typeparam>
        /// <param name="test">The test to add the sources to.</param>
        /// <param name="one">The second file, before the fix.</param>
        /// <param name="oneFixed">The second file, after the fix.</param>
        /// <param name="other">The second project's file, before the fix.</param>
        /// <param name="otherFixed">The second project's file, after the fix.</param>
        /// <param name="expected">The diagnostics in those files.</param>
        internal static void AddPair<TAnalyzer, TCodeFix>(
            BreakdanceCodeFixTest<TAnalyzer, TCodeFix> test,
            string one,
            string oneFixed,
            string other,
            string otherFixed,
            params DiagnosticResult[] expected)
            where TAnalyzer : Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer, new()
            where TCodeFix : Microsoft.CodeAnalysis.CodeFixes.CodeFixProvider, new()
        {
            ArgumentNullException.ThrowIfNull(test);
            ArgumentNullException.ThrowIfNull(one);
            ArgumentNullException.ThrowIfNull(oneFixed);
            ArgumentNullException.ThrowIfNull(other);
            ArgumentNullException.ThrowIfNull(otherFixed);
            ArgumentNullException.ThrowIfNull(expected);

            test.TestState.Sources.Add(one);
            test.FixedState.Sources.Add(oneFixed);
            test.TestState.Sources.Add(Quiet);
            test.FixedState.Sources.Add(Quiet);
            test.TestState.AdditionalProjects.Add("Other", new SolutionState("Other", LanguageNames.CSharp, "Test", ".cs"));
            test.TestState.AdditionalProjects["Other"].Sources.Add(other);
            test.FixedState.AdditionalProjects.Add("Other", new SolutionState("Other", LanguageNames.CSharp, "Test", ".cs"));
            test.FixedState.AdditionalProjects["Other"].Sources.Add(otherFixed);
            foreach (var reference in test.TestState.AdditionalReferences)
            {
                test.TestState.AdditionalProjects["Other"].AdditionalReferences.Add(reference);
                test.FixedState.AdditionalProjects["Other"].AdditionalReferences.Add(reference);
            }

            test.TestState.ExpectedDiagnostics.AddRange(expected);
        }

        /// <summary>
        /// A WebAssembly Headless test with one Circuit assertion.
        /// </summary>
        /// <param name="id">The markup id of the assertion.</param>
        /// <param name="name">The class name.</param>
        /// <returns>The source.</returns>
        internal static string Circuit(int id, string name)
        {
            RequireName(name);
            return $$"""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                [DoNotParallelize]
                public class {{name}} : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public {{name}}() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void T() { {|#{{id}}:Circuit.ShouldHaveOpened()|}; }
                }
                """;
        }

        /// <summary>
        /// The Circuit test after the assertion is removed.
        /// </summary>
        /// <param name="name">The class name.</param>
        /// <returns>The source.</returns>
        internal static string CircuitFixed(string name)
        {
            RequireName(name);
            return $$"""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                [DoNotParallelize]
                public class {{name}} : CloudNimble.Breakdance.Blazor.Headless.BlazorHeadlessBreakdanceTestBase<App>
                {
                    public {{name}}() { UseClientAssembly<Client>(CloudNimble.Breakdance.Blazor.Headless.InteractiveMode.WebAssembly); }
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void T() { }
                }
                """;
        }

        /// <summary>
        /// A Headless test class that calls <c>TestSetupAsync</c>.
        /// </summary>
        /// <param name="id">The markup id of the class name.</param>
        /// <param name="name">The class name.</param>
        /// <param name="parallel">Whether the class already has <c>[DoNotParallelize]</c>.</param>
        /// <returns>The source.</returns>
        internal static string Headless(int id, string name, bool parallel)
        {
            RequireName(name);
            return $$"""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                {{(parallel ? "[DoNotParallelize]" : "")}}
                public class {|#{{id}}:{{name}}|} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void T() { }
                }
                """;
        }

        /// <summary>
        /// The Headless test after <c>[DoNotParallelize]</c> is added or left in place.
        /// </summary>
        /// <param name="name">The class name.</param>
        /// <param name="parallel">Whether the class has <c>[DoNotParallelize]</c>.</param>
        /// <returns>The source.</returns>
        internal static string HeadlessFixed(string name, bool parallel)
        {
            RequireName(name);
            return $$"""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                {{(parallel ? "[DoNotParallelize]" : "")}}
                public class {{name}} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                    [TestMethod] public void T() { }
                }
                """;
        }

        /// <summary>
        /// A Headless test class with no setup call.
        /// </summary>
        /// <param name="id">The markup id of the class name.</param>
        /// <param name="name">The class name.</param>
        /// <returns>The source.</returns>
        internal static string MissingSetup(int id, string name)
        {
            RequireName(name);
            return $$"""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                [DoNotParallelize]
                public class {|#{{id}}:{{name}}|} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestMethod] public void T() { }
                }
                """;
        }

        /// <summary>
        /// The Headless test after setup and teardown are added.
        /// </summary>
        /// <param name="name">The class name.</param>
        /// <returns>The source.</returns>
        internal static string MissingSetupFixed(string name)
        {
            RequireName(name);
            return $$"""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                [DoNotParallelize]
                public class {{name}} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                [TestInitialize]
                public global::System.Threading.Tasks.Task SetupAsync() => TestSetupAsync();
                [TestCleanup]
                public global::System.Threading.Tasks.Task TearDownAsync() => TestTearDownAsync();
                    [TestMethod] public void T() { }
                }
                """;
        }

        /// <summary>
        /// A Headless test whose setup calls the synchronous method.
        /// </summary>
        /// <param name="id">The markup id of the call.</param>
        /// <param name="name">The class name.</param>
        /// <returns>The source.</returns>
        internal static string SyncHeadless(int id, string name)
        {
            RequireName(name);
            return $$"""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                [DoNotParallelize]
                public class {{name}} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public void Setup() => {|#{{id}}:TestSetup()|};
                    [TestMethod] public void T() { }
                }
                """;
        }

        /// <summary>
        /// The Headless test after the setup call becomes <c>TestSetupAsync</c>.
        /// </summary>
        /// <param name="name">The class name.</param>
        /// <returns>The source.</returns>
        internal static string SyncHeadlessFixed(string name)
        {
            RequireName(name);
            return $$"""
                using Microsoft.VisualStudio.TestTools.UnitTesting;
                [TestClass]
                [DoNotParallelize]
                public class {{name}} : CloudNimble.Breakdance.AspNetCore.Headless.AspNetCoreHeadlessBreakdanceTestBase
                {
                    [TestInitialize] public global::System.Threading.Tasks.Task Setup() => TestSetupAsync();
                    [TestMethod] public void T() { }
                }
                """;
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Fails when <paramref name="name"/> is missing.
        /// </summary>
        /// <param name="name">The class name.</param>
        internal static void RequireName(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
        }

        #endregion

    }

}
