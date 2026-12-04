using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using CloudNimble.Breakdance.Tools;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Checks how <c>dotnet breakdance generate</c> adds and updates the Breakdance block in real <c>Directory.Build.targets</c> files.
    /// </summary>
    [TestClass]
    public class DirectoryBuildTargetsWriterTests
    {

        #region Fields

        private BreakdanceTestProject _testProject = null!;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the <c>Directory.Build.targets</c> path in the test folder.
        /// </summary>
        private string FilePath => Path.Combine(_testProject.Directory, DirectoryBuildTargetsWriter.FileName);

        #endregion

        #region Public Methods

        [TestInitialize]
        public void TestInitialize() => _testProject = new BreakdanceTestProject();

        [TestCleanup]
        public void TestCleanup() => _testProject.Dispose();

        [TestMethod]
        public void Remove_WithoutAFile_ReturnsUnchanged()
        {
            DirectoryBuildTargetsWriter.Remove(_testProject.Directory).Should().Be(DirectoryBuildTargetsChange.Unchanged);
            File.Exists(FilePath).Should().BeFalse();
        }

        [TestMethod]
        public void Remove_WhenTheFileHoldsOnlyTheBlock_DeletesIt()
        {
            DirectoryBuildTargetsWriter.Write(_testProject.Directory);

            DirectoryBuildTargetsWriter.Remove(_testProject.Directory).Should().Be(DirectoryBuildTargetsChange.Deleted);
            File.Exists(FilePath).Should().BeFalse();
        }

        [TestMethod]
        public void Remove_WhenTheFileHoldsMore_RestoresItAsItWasBeforeTheBlock()
        {
            var original = """
                <Project>

                    <!-- My settings. -->
                    <PropertyGroup>
                        <Nullable>enable</Nullable>
                    </PropertyGroup>

                </Project>
                """;
            File.WriteAllText(FilePath, original);
            DirectoryBuildTargetsWriter.Write(_testProject.Directory);

            DirectoryBuildTargetsWriter.Remove(_testProject.Directory).Should().Be(DirectoryBuildTargetsChange.Removed);
            File.ReadAllText(FilePath).ReplaceLineEndings("\n").Should().Be(original.ReplaceLineEndings("\n"));
        }

        [TestMethod]
        public void Remove_WithoutTheBlock_LeavesTheFile()
        {
            var original = "<Project>\n    <PropertyGroup Label=\"Mine\" />\n</Project>\n";
            File.WriteAllText(FilePath, original);

            DirectoryBuildTargetsWriter.Remove(_testProject.Directory).Should().Be(DirectoryBuildTargetsChange.Unchanged);
            File.ReadAllText(FilePath).Should().Be(original);
        }

        [TestMethod]
        public void Write_WithoutAFile_CreatesItWithTheBlock()
        {
            DirectoryBuildTargetsWriter.Write(_testProject.Directory).Should().Be(DirectoryBuildTargetsChange.Created);

            var block = GetBlocks(XDocument.Load(FilePath)).Should().ContainSingle().Subject;
            block.Attribute("Condition")!.Value.Should().Be("'$(BreakdanceGenerate)' == 'true' and '$(BreakdanceImported)' != 'true'");
            block.Elements().Select(element => $"{element.Name.LocalName}={element.Value}").Should().Equal("IsTestProject=false", "IsTestingPlatformApplication=false");
            block.Nodes().OfType<XComment>().Single().Value.Should().Contain("only saves time in VSTest mode");
        }

        [TestMethod]
        public void Write_Twice_LeavesTheFileUnchanged()
        {
            DirectoryBuildTargetsWriter.Write(_testProject.Directory);
            var first = File.ReadAllText(FilePath);

            DirectoryBuildTargetsWriter.Write(_testProject.Directory).Should().Be(DirectoryBuildTargetsChange.Unchanged);
            File.ReadAllText(FilePath).Should().Be(first);
        }

        [TestMethod]
        public void Write_WithAFileWithoutTheBlock_AddsItAndKeepsTheRest()
        {
            var original = """
                <Project>

                    <!-- My settings. -->
                    <PropertyGroup>
                        <Nullable>enable</Nullable>
                    </PropertyGroup>

                </Project>
                """;
            File.WriteAllText(FilePath, original);

            DirectoryBuildTargetsWriter.Write(_testProject.Directory).Should().Be(DirectoryBuildTargetsChange.Updated);

            var text = File.ReadAllText(FilePath);
            text.Should().StartWith("""
                <Project>

                    <!-- My settings. -->
                    <PropertyGroup>
                        <Nullable>enable</Nullable>
                    </PropertyGroup>

                    <PropertyGroup Label="Breakdance"
                """.ReplaceLineEndings(Environment.NewLine), "the existing content and its formatting are kept");
            text.Should().NotStartWith("<?xml", "a file without a declaration does not get one");
            GetBlocks(XDocument.Parse(text)).Should().ContainSingle();
        }

        [TestMethod]
        public void Write_WithAnOlderBlock_ReplacesIt()
        {
            File.WriteAllText(FilePath, """
                <Project>
                    <PropertyGroup Label="Breakdance" Condition="'$(BreakdanceGenerate)' == 'true'">
                        <IsTestProject>false</IsTestProject>
                    </PropertyGroup>
                    <PropertyGroup>
                        <Nullable>enable</Nullable>
                    </PropertyGroup>
                </Project>
                """);

            DirectoryBuildTargetsWriter.Write(_testProject.Directory).Should().Be(DirectoryBuildTargetsChange.Updated);

            var document = XDocument.Load(FilePath);
            GetBlocks(document).Should().ContainSingle().Which.Attribute("Condition")!.Value.Should().Contain("BreakdanceImported");
            document.Root!.Elements("PropertyGroup").Last().Element("Nullable")!.Value.Should().Be("enable");
        }

        [TestMethod]
        public void Write_WithTheMSBuildNamespace_AddsTheBlockInThatNamespace()
        {
            XNamespace msbuild = "http://schemas.microsoft.com/developer/msbuild/2003";
            File.WriteAllText(FilePath, $"""<Project xmlns="{msbuild}"></Project>""");

            DirectoryBuildTargetsWriter.Write(_testProject.Directory);

            var block = XDocument.Load(FilePath).Root!.Element(msbuild + "PropertyGroup");
            block.Should().NotBeNull("the block must be in the file's namespace, or MSBuild rejects the file");
            block!.Element(msbuild + "IsTestProject")!.Value.Should().Be("false");
        }

        [TestMethod]
        public void Write_WithMalformedXml_ThrowsAndLeavesTheFile()
        {
            File.WriteAllText(FilePath, "<Project>");

            var act = () => DirectoryBuildTargetsWriter.Write(_testProject.Directory);

            act.Should().Throw<XmlException>();
            File.ReadAllText(FilePath).Should().Be("<Project>");
        }

        [TestMethod]
        public void Write_WithARootThatIsNotProject_Throws()
        {
            File.WriteAllText(FilePath, "<Configuration />");

            var act = () => DirectoryBuildTargetsWriter.Write(_testProject.Directory);

            act.Should().Throw<InvalidOperationException>().WithMessage("*not an MSBuild project file*");
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Finds the Breakdance blocks in a project file.
        /// </summary>
        /// <param name="document">The project file.</param>
        /// <returns>The <c>PropertyGroup</c> elements labeled <see cref="DirectoryBuildTargetsWriter.BlockLabel"/>.</returns>
        private static XElement[] GetBlocks(XDocument document) =>
            document.Root!.Elements().Where(element => element.Name.LocalName == "PropertyGroup"
                && (string)element.Attribute("Label") == DirectoryBuildTargetsWriter.BlockLabel).ToArray();

        #endregion

    }

}
