using System;
using System.IO;
using CloudNimble.Breakdance.Analyzers.CodeFixes;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies <see cref="BreakdanceTestAssemblyFixAllAction"/>.
    /// </summary>
    [TestClass]
    public class BreakdanceTestAssemblyFixAllActionTests
    {

        #region Public Methods

        /// <summary>
        /// A project file that contains the item has items.
        /// </summary>
        [TestMethod]
        public void HasItems_WhenTheFileContainsTheItem_ReturnsTrue()
        {
            var path = WriteProject("""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <AssemblyAttribute Include="CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly" />
                  </ItemGroup>
                </Project>
                """);
            try
            {
                BreakdanceTestAssemblyFixAllAction.HasItems(path).Should().BeTrue();
            }
            finally
            {
                File.Delete(path);
            }
        }

        /// <summary>
        /// A missing path, a missing file, a file with no item, and invalid XML do not have items.
        /// </summary>
        [TestMethod]
        public void HasItems_WhenTheFileHasNoItem_ReturnsFalse()
        {
            var empty = WriteProject("""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="MSTest" Version="4.*" />
                  </ItemGroup>
                </Project>
                """);
            var invalid = WriteProject("<Project");
            var missing = Path.Combine(Path.GetTempPath(), $"bd_{Guid.NewGuid():N}.csproj");
            try
            {
                BreakdanceTestAssemblyFixAllAction.HasItems(null).Should().BeFalse();
                BreakdanceTestAssemblyFixAllAction.HasItems("").Should().BeFalse();
                BreakdanceTestAssemblyFixAllAction.HasItems(" ").Should().BeFalse();
                BreakdanceTestAssemblyFixAllAction.HasItems(missing).Should().BeFalse();
                BreakdanceTestAssemblyFixAllAction.HasItems(empty).Should().BeFalse();
                BreakdanceTestAssemblyFixAllAction.HasItems(invalid).Should().BeFalse();
                BreakdanceTestAssemblyFixAllAction.HasItems(Path.GetTempPath()).Should().BeFalse();
            }
            finally
            {
                File.Delete(empty);
                File.Delete(invalid);
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Writes <paramref name="text"/> to a temporary project file.
        /// </summary>
        private static string WriteProject(string text)
        {
            var path = Path.Combine(Path.GetTempPath(), $"bd_{Guid.NewGuid():N}.csproj");
            File.WriteAllText(path, text);

            return path;
        }

        #endregion

    }

}
