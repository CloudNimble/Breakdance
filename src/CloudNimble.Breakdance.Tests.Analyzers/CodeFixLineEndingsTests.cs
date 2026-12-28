using System;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies <see cref="CodeFixLineEndings"/>.
    /// </summary>
    [TestClass]
    public class CodeFixLineEndingsTests
    {

        #region Public Methods

        [TestMethod]
        public void Normalize_WhenTheFileUsesLineFeed_KeepsLineFeed()
        {
            var root = SyntaxFactory.ParseCompilationUnit("class C\n{\n}\n");

            var normalized = CodeFixLineEndings.Normalize(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("N")), root);

            normalized.ToFullString().Should().NotContain("\r");
            CodeFixLineEndings.Text(root).Should().Be("\n");
        }

        [TestMethod]
        public void Normalize_WhenTheFileUsesCarriageReturnLineFeed_KeepsCarriageReturnLineFeed()
        {
            var root = SyntaxFactory.ParseCompilationUnit("class C\r\n{\r\n}\r\n");

            var normalized = CodeFixLineEndings.Normalize(SyntaxFactory.ParseCompilationUnit("class C\n{\n}\n"), root);

            CodeFixLineEndings.Text(root).Should().Be("\r\n");
            CodeFixLineEndings.Trivia(root).ToFullString().Should().Be("\r\n");
            normalized.ToFullString().Should().Contain("\r\n");
            normalized.ToFullString().Replace("\r\n", string.Empty).Should().NotContain("\n");
        }

        [TestMethod]
        public void Text_WhenTheFileHasNoLineEnding_UsesALineFeed()
        {
            var root = SyntaxFactory.ParseCompilationUnit("class C { }");

            CodeFixLineEndings.Text(root).Should().Be("\n");
        }

        [TestMethod]
        public void Text_WhenTheNodeIsNull_Throws()
        {
            Action act = () => CodeFixLineEndings.Text(null!);

            act.Should().Throw<ArgumentNullException>().WithParameterName("node");
        }

        [TestMethod]
        public void Trivia_WhenTheNodeIsNull_Throws()
        {
            Action act = () => CodeFixLineEndings.Trivia(null!);

            act.Should().Throw<ArgumentNullException>().WithParameterName("node");
        }

        [TestMethod]
        public void Normalize_WhenTheNodeIsNull_Throws()
        {
            var root = SyntaxFactory.ParseCompilationUnit("class C { }");
            Action act = () => CodeFixLineEndings.Normalize<CompilationUnitSyntax>(null!, root);

            act.Should().Throw<ArgumentNullException>().WithParameterName("node");
        }

        [TestMethod]
        public void Normalize_WhenTheDocumentIsNull_Throws()
        {
            var node = SyntaxFactory.ParseCompilationUnit("class C { }");
            Action act = () => CodeFixLineEndings.Normalize(node, null!);

            act.Should().Throw<ArgumentNullException>().WithParameterName("document");
        }

        #endregion

    }

}
