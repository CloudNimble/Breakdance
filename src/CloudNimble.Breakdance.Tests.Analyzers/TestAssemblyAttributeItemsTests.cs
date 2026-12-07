using System.IO;
using System.Linq;
using System.Text;
using CloudNimble.Breakdance.Analyzers;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies that <see cref="TestAssemblyAttributeItems"/> removes every form of the <c>[BreakdanceTestAssembly]</c> item and
    /// keeps the rest of the file as it was.
    /// </summary>
    [TestClass]
    public class TestAssemblyAttributeItemsTests
    {

        #region Public Methods

        [TestMethod]
        [DataRow("CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly", "Include", DisplayName = "Short name")]
        [DataRow("CloudNimble.Breakdance.Assemblies.BreakdanceTestAssemblyAttribute", "Include", DisplayName = "Attribute suffix")]
        [DataRow("global::CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly", "Include", DisplayName = "global:: prefix")]
        [DataRow(" CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly ", "Include", DisplayName = "Surrounding spaces")]
        [DataRow("CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly", "Update", DisplayName = "Update item")]
        public void TryRemove_RemovesTheItem_AndItsNowEmptyItemGroup(string name, string itemAttribute)
        {
            var project = $"""
                <Project Sdk="Microsoft.NET.Sdk">

                	<PropertyGroup>
                		<TargetFramework>net10.0</TargetFramework>
                	</PropertyGroup>

                	<ItemGroup>
                		<AssemblyAttribute {itemAttribute}="{name}" />
                	</ItemGroup>

                	<ItemGroup>
                		<PackageReference Include="MSTest" Version="4.*" />
                	</ItemGroup>

                </Project>
                """;

            TestAssemblyAttributeItems.TryRemove(project, out var updated).Should().BeTrue();

            updated.Should().Be("""
                <Project Sdk="Microsoft.NET.Sdk">

                	<PropertyGroup>
                		<TargetFramework>net10.0</TargetFramework>
                	</PropertyGroup>

                	<ItemGroup>
                		<PackageReference Include="MSTest" Version="4.*" />
                	</ItemGroup>

                </Project>
                """);
        }

        [TestMethod]
        public void TryRemove_KeepsTheOtherItemsInTheGroup_AndItsComments()
        {
            const string project = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <AssemblyAttribute Include="System.CLSCompliant">
                      <_Parameter1>true</_Parameter1>
                    </AssemblyAttribute>
                    <AssemblyAttribute Include="CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly" />
                  </ItemGroup>
                  <ItemGroup>
                    <!-- Breakdance marker -->
                    <AssemblyAttribute Include="CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly"></AssemblyAttribute>
                  </ItemGroup>
                </Project>
                """;

            TestAssemblyAttributeItems.TryRemove(project, out var updated).Should().BeTrue();

            updated.Should().Be("""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <AssemblyAttribute Include="System.CLSCompliant">
                      <_Parameter1>true</_Parameter1>
                    </AssemblyAttribute>
                  </ItemGroup>
                  <ItemGroup>
                    <!-- Breakdance marker -->
                  </ItemGroup>
                </Project>
                """);
        }

        [TestMethod]
        public void TryRemove_AnItemWithParameterElements_RemovesTheWholeItem()
        {
            // The form MSTest documents for [Parallelize] in a project file: the constructor arguments as _ParameterN elements.
            const string project = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <AssemblyAttribute Include="Microsoft.VisualStudio.TestTools.UnitTesting.Parallelize">
                      <_Parameter1>Workers = 0</_Parameter1>
                      <_Parameter1_IsLiteral>true</_Parameter1_IsLiteral>
                    </AssemblyAttribute>
                    <AssemblyAttribute Include="CloudNimble.Breakdance.Assemblies.BreakdanceTestAssemblyAttribute">
                      <_Parameter1>true</_Parameter1>
                      <_Parameter1_IsLiteral>true</_Parameter1_IsLiteral>
                    </AssemblyAttribute>
                  </ItemGroup>
                </Project>
                """;

            TestAssemblyAttributeItems.TryRemove(project, out var updated).Should().BeTrue();

            updated.Should().Be("""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <AssemblyAttribute Include="Microsoft.VisualStudio.TestTools.UnitTesting.Parallelize">
                      <_Parameter1>Workers = 0</_Parameter1>
                      <_Parameter1_IsLiteral>true</_Parameter1_IsLiteral>
                    </AssemblyAttribute>
                  </ItemGroup>
                </Project>
                """);
        }

        [TestMethod]
        public void TryRemove_InALegacyProjectWithTheMSBuildNamespace_KeepsTheDeclarationAndCrLfLineEndings()
        {
            var project = string.Join("\r\n",
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>",
                "<Project ToolsVersion=\"15.0\" xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">",
                "  <PropertyGroup>",
                "    <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>",
                "  </PropertyGroup>",
                "  <ItemGroup>",
                "    <AssemblyAttribute Include=\"CloudNimble.Breakdance.Assemblies.BreakdanceTestAssemblyAttribute\" />",
                "  </ItemGroup>",
                "  <ItemGroup>",
                "    <Compile Include=\"Properties\\AssemblyInfo.cs\" />",
                "  </ItemGroup>",
                "</Project>",
                "");

            TestAssemblyAttributeItems.TryRemove(project, out var updated).Should().BeTrue();

            updated.Should().Be(string.Join("\r\n",
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>",
                "<Project ToolsVersion=\"15.0\" xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">",
                "  <PropertyGroup>",
                "    <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>",
                "  </PropertyGroup>",
                "  <ItemGroup>",
                "    <Compile Include=\"Properties\\AssemblyInfo.cs\" />",
                "  </ItemGroup>",
                "</Project>",
                ""));
        }

        [TestMethod]
        [DataRow("""<Project><ItemGroup><AssemblyAttribute Include="System.CLSCompliant" /></ItemGroup></Project>""", DisplayName = "Another attribute")]
        [DataRow("""<Project><ItemGroup><Using Include="CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly" /></ItemGroup></Project>""", DisplayName = "Another item type")]
        [DataRow("""<Project><ItemGroup><AssemblyAttribute Include="CloudNimble.Breakdance.Assemblies.BreakdanceTestAssemblyHelper" /></ItemGroup></Project>""", DisplayName = "A longer name")]
        public void TryRemove_WithoutTheItem_ChangesNothing(string project)
        {
            TestAssemblyAttributeItems.TryRemove(project, out var updated).Should().BeFalse();
            updated.Should().BeSameAs(project);
        }

        [TestMethod]
        public void TryRemove_OnEveryMSBuildFileInTheRepository_GivesBackTheOriginalText()
        {
            // Real files have what small fixtures don't: single-quoted conditions, item transforms with '->', comments, tabs,
            // and attribute values on several lines. Injecting the item and removing it must give the file back unchanged.
            var files = Directory.EnumerateFiles(BreakdanceTestProject.SourceRoot, "*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith("proj", System.StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path).StartsWith("Directory.Build.", System.StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".props", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".targets", System.StringComparison.OrdinalIgnoreCase))
                .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(segment => segment is "bin" or "obj" or "node_modules"))
                .ToList();
            files.Should().HaveCountGreaterThan(20);

            foreach (var file in files)
            {
                var original = File.ReadAllText(file);
                var lineEnding = original.Contains("\r\n") ? "\r\n" : "\n";
                var end = original.LastIndexOf("</Project>", System.StringComparison.Ordinal);
                var insertAt = original.Substring(0, end).TrimEnd().Length;
                var injected = original.Insert(insertAt,
                    $"{lineEnding}\t<ItemGroup>{lineEnding}\t\t<AssemblyAttribute Include=\"CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly\" />{lineEnding}\t</ItemGroup>");

                TestAssemblyAttributeItems.TryRemove(injected, out var updated).Should().BeTrue(file);
                updated.Should().Be(original, file);
            }
        }

        [TestMethod]
        [DataRow(true, DisplayName = "With a byte order mark")]
        [DataRow(false, DisplayName = "Without a byte order mark")]
        public void TryRemoveFromFile_KeepsTheByteOrderMark_OnlyWhenTheFileHadOne(bool byteOrderMark)
        {
            var path = Path.Combine(Path.GetTempPath(), $"bd_{System.Guid.NewGuid():N}.csproj");
            try
            {
                File.WriteAllText(path, """
                    <Project Sdk="Microsoft.NET.Sdk">
                      <ItemGroup>
                        <AssemblyAttribute Include="CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly" />
                      </ItemGroup>
                    </Project>
                    """, new UTF8Encoding(byteOrderMark));

                TestAssemblyAttributeItems.TryRemoveFromFile(path).Should().BeTrue();
                TestAssemblyAttributeItems.TryRemoveFromFile(path).Should().BeFalse();

                var bytes = File.ReadAllBytes(path);
                bytes.Take(3).SequenceEqual(Encoding.UTF8.GetPreamble()).Should().Be(byteOrderMark);
                File.ReadAllText(path).Should().Be("""
                    <Project Sdk="Microsoft.NET.Sdk">
                    </Project>
                    """);
            }
            finally
            {
                File.Delete(path);
            }
        }

        #endregion

    }

}
