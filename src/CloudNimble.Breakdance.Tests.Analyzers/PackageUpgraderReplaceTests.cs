using CloudNimble.Breakdance.Tools;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies that <see cref="PackageUpgrader.TryReplaceLegacyPackage"/> renames the legacy package in place, keeping its version
    /// however it is written.
    /// </summary>
    [TestClass]
    public class PackageUpgraderReplaceTests
    {

        #region Public Methods

        [TestMethod]
        [DataRow("""<PackageReference Include="Breakdance.Extensions.MSTest2" Version="9.0.0" />""", """<PackageReference Include="Breakdance.Assemblies" Version="9.0.0" />""", DisplayName = "Literal version")]
        [DataRow("""<PackageReference Include="Breakdance.Extensions.MSTest2" Version="$(BreakdanceVersion)" />""", """<PackageReference Include="Breakdance.Assemblies" Version="$(BreakdanceVersion)" />""", DisplayName = "Property version")]
        [DataRow("""<PackageReference Include='breakdance.extensions.mstest2'><Version>$(V)</Version></PackageReference>""", """<PackageReference Include='Breakdance.Assemblies'><Version>$(V)</Version></PackageReference>""", DisplayName = "Version element, other case, single quotes")]
        [DataRow("""<PackageReference Include="Breakdance.Extensions.MSTest2" />""", """<PackageReference Include="Breakdance.Assemblies" />""", DisplayName = "Central package management")]
        [DataRow("""<PackageReference Include="Breakdance.Extensions.MSTest2" VersionOverride="$(V)" PrivateAssets="all" />""", """<PackageReference Include="Breakdance.Assemblies" VersionOverride="$(V)" PrivateAssets="all" />""", DisplayName = "VersionOverride")]
        [DataRow("""<PackageVersion Include="Breakdance.Extensions.MSTest2" Version="$(BreakdanceVersion)" />""", """<PackageVersion Include="Breakdance.Assemblies" Version="$(BreakdanceVersion)" />""", DisplayName = "Directory.Packages.props")]
        [DataRow("""<PackageReference Update="Breakdance.Extensions.MSTest2" Version="9.0.0" />""", """<PackageReference Update="Breakdance.Assemblies" Version="9.0.0" />""", DisplayName = "Update item")]
        public void TryReplaceLegacyPackage_RenamesTheItem_AndKeepsItsVersion(string item, string expected)
        {
            var project = Wrap(item);

            PackageUpgrader.TryReplaceLegacyPackage(project, out var updated).Should().BeTrue();

            updated.Should().Be(Wrap(expected));
        }

        [TestMethod]
        public void TryReplaceLegacyPackage_InEveryConditionalGroup_RenamesEachItem()
        {
            var project = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup Condition="'$(TargetFramework)' == 'net10.0'">
                    <PackageReference Include="Breakdance.Extensions.MSTest2" Version="10.*" />
                  </ItemGroup>
                  <ItemGroup Condition="'$(TargetFramework)' == 'net48'">
                    <PackageReference Include="Breakdance.Extensions.MSTest2" Version="9.*" />
                  </ItemGroup>
                </Project>
                """;

            PackageUpgrader.TryReplaceLegacyPackage(project, out var updated).Should().BeTrue();

            updated.Should().Be(project.Replace("Breakdance.Extensions.MSTest2", "Breakdance.Assemblies"));
        }

        [TestMethod]
        public void TryReplaceLegacyPackage_WhenTheFileAlreadyHasAssemblies_RemovesTheLegacyItem()
        {
            var project = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Breakdance.Assemblies" Version="$(BreakdanceVersion)" />
                    <PackageReference Include="Breakdance.Extensions.MSTest2" Version="$(BreakdanceVersion)" />
                    <PackageReference Include="MSTest" Version="4.*" />
                  </ItemGroup>
                </Project>
                """;

            PackageUpgrader.TryReplaceLegacyPackage(project, out var updated).Should().BeTrue();

            updated.Should().Be("""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Breakdance.Assemblies" Version="$(BreakdanceVersion)" />
                    <PackageReference Include="MSTest" Version="4.*" />
                  </ItemGroup>
                </Project>
                """);
        }

        [TestMethod]
        [DataRow("""<PackageReference Include="Breakdance.Assemblies" Version="10.*" />""", DisplayName = "Only Assemblies")]
        [DataRow("""<PackageReference Include="Breakdance.Extensions.MSTest2.Extra" Version="1.0.0" />""", DisplayName = "A longer id")]
        [DataRow("""<Reference Include="Breakdance.Extensions.MSTest2" />""", DisplayName = "An assembly reference")]
        public void TryReplaceLegacyPackage_WithoutTheLegacyPackage_ChangesNothing(string item)
        {
            var project = Wrap(item);

            PackageUpgrader.TryReplaceLegacyPackage(project, out var updated).Should().BeFalse();

            updated.Should().BeSameAs(project);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Puts an item in a project file.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>The project file's text.</returns>
        private static string Wrap(string item) => $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                {item}
              </ItemGroup>
            </Project>
            """;

        #endregion

    }

}
