using System.Linq;
using System.Threading.Tasks;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies that overriding <see cref="BreakdanceRoslynTestBase.LanguageVersion"/> changes the C# version of every test in the
    /// class, through the factories and through <see cref="BreakdanceRoslynTestBase.RunGenerator"/>.
    /// </summary>
    [TestClass]
    public class LanguageVersionOverrideTests : BreakdanceRoslynTestBase
    {

        #region Properties

        /// <inheritdoc />
        public override LanguageVersion LanguageVersion => LanguageVersion.CSharp12;

        #endregion

        #region Public Methods

        [TestMethod]
        public async Task CreateAnalyzerTest_UsesTheClassLanguageVersion()
        {
            await CreateAnalyzerTest<BreakdanceLanguageVersionAnalyzer>(
                "{|#0:namespace|} App { class C { } }",
                new DiagnosticResult("BREAK0400", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("12.0", 14))
                .RunAsync(CurrentTestContext.CancellationToken);
        }

        [TestMethod]
        public void RunGenerator_UsesTheClassLanguageVersion()
        {
            var result = RunGenerator(new LanguageVersionGenerator(), "class A { }");

            result.Results.Single().GeneratedSources.Single().SourceText.ToString().Should().Be("// 12.0");
        }

        #endregion

    }

}
