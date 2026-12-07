using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CloudNimble.Breakdance.Tools
{

    /// <summary>
    /// Provides methods that add, update, or remove the Breakdance block in a solution's <c>Directory.Build.targets</c>. This class
    /// cannot be inherited. When baselines are generated with <c>-p:BreakdanceGenerate=true</c>, as <c>dotnet breakdance generate</c>
    /// does in VSTest mode, the block keeps test projects that do not use Breakdance from running their tests. VSTest mode still builds them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A NuGet package's files load only into projects that reference it, so the block has to live in a file every project loads.
    /// It recognizes Breakdance projects by <c>BreakdanceImported</c>, which Breakdance.Assemblies' targets set. Package targets
    /// load before <c>Directory.Build.targets</c>, so the property is known when the block is evaluated.
    /// </para>
    /// <para>
    /// The block is the <c>PropertyGroup</c> labeled <see cref="BlockLabel"/>; the rest of the file is left as it is. A project
    /// with a closer <c>Directory.Build.targets</c> of its own that does not import this one does not get the block.
    /// </para>
    /// <para>
    /// The block is needed only in VSTest mode, so <c>dotnet breakdance generate</c> removes it in Microsoft.Testing.Platform
    /// mode (user decision).
    /// </para>
    /// </remarks>
    public static class DirectoryBuildTargetsWriter
    {

        #region Fields

        /// <summary>
        /// Specifies the <c>Label</c> of the Breakdance <c>PropertyGroup</c>, which identifies the block to replace or remove.
        /// </summary>
        public const string BlockLabel = "Breakdance";

        /// <summary>
        /// Specifies the file name MSBuild looks for in a project's folder and its parents.
        /// </summary>
        public const string FileName = "Directory.Build.targets";

        /// <summary>
        /// Specifies the Breakdance block, indented for a direct child of <c>Project</c>.
        /// </summary>
        private const string Block = """
                <PropertyGroup Label="Breakdance" Condition="'$(BreakdanceGenerate)' == 'true' and '$(BreakdanceImported)' != 'true'">
                    <!--
                        Added and kept up to date by 'dotnet breakdance generate', which removes it again when the repository
                        switches to Microsoft.Testing.Platform. It only saves time in VSTest mode: when baselines are generated with
                        -p:BreakdanceGenerate=true, test projects that do not use Breakdance (they have no BreakdanceImported
                        property) are built but their tests do not run. Normal builds and test runs are unaffected, and deleting
                        this block only makes generation slower.
                    -->
                    <IsTestProject>false</IsTestProject>
                    <IsTestingPlatformApplication>false</IsTestingPlatformApplication>
                </PropertyGroup>
            """;

        /// <summary>
        /// Specifies the indentation of a direct child of <c>Project</c>.
        /// </summary>
        private const string Indent = "    ";

        #endregion

        #region Public Methods

        /// <summary>
        /// Removes the Breakdance block from the <c>Directory.Build.targets</c> in a folder, and deletes the file when nothing else
        /// is left in it.
        /// </summary>
        /// <param name="folder">The folder that holds the file, normally the solution's.</param>
        /// <returns>
        /// One of the enumeration values that specifies what was done to the file; <see cref="DirectoryBuildTargetsChange.Unchanged"/> when there was no block.
        /// </returns>
        /// <exception cref="DirectoryNotFoundException">
        /// The folder does not exist.
        /// </exception>
        /// <exception cref="XmlException">
        /// The existing file is not well-formed XML.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The existing file's root element is not <c>Project</c>.
        /// </exception>
        /// <example>
        /// <code>
        /// var change = DirectoryBuildTargetsWriter.Remove(Path.GetDirectoryName(solutionPath));
        /// </code>
        /// </example>
        public static DirectoryBuildTargetsChange Remove(string folder)
        {
            var path = GetPath(folder);
            if (!File.Exists(path))
            {
                return DirectoryBuildTargetsChange.Unchanged;
            }

            var (document, root) = Load(path);
            var existing = FindBlock(root);
            if (existing is null)
            {
                return DirectoryBuildTargetsChange.Unchanged;
            }

            // The whitespace written before the block goes with it.
            if (existing.PreviousNode is XText { Value: var leading } leadingText && string.IsNullOrWhiteSpace(leading))
            {
                leadingText.Remove();
            }

            existing.Remove();

            if (root.Nodes().All(node => node is XText { Value: var text } && string.IsNullOrWhiteSpace(text)) && !root.Attributes().Any(attribute => !attribute.IsNamespaceDeclaration))
            {
                File.Delete(path);
                return DirectoryBuildTargetsChange.Deleted;
            }

            Save(document, path);
            return DirectoryBuildTargetsChange.Removed;
        }

        /// <summary>
        /// Adds the Breakdance block to the <c>Directory.Build.targets</c> in a folder, creating the file when needed, or replaces
        /// an older block.
        /// </summary>
        /// <param name="folder">The folder that holds the file, normally the solution's.</param>
        /// <returns>
        /// One of the enumeration values that specifies what was done to the file.
        /// </returns>
        /// <exception cref="DirectoryNotFoundException">
        /// The folder does not exist.
        /// </exception>
        /// <exception cref="XmlException">
        /// The existing file is not well-formed XML.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The existing file's root element is not <c>Project</c>.
        /// </exception>
        /// <example>
        /// <code>
        /// var change = DirectoryBuildTargetsWriter.Write(Path.GetDirectoryName(solutionPath));
        /// </code>
        /// </example>
        public static DirectoryBuildTargetsChange Write(string folder)
        {
            var path = GetPath(folder);
            if (!File.Exists(path))
            {
                File.WriteAllText(path, $"<Project>{Environment.NewLine}{Environment.NewLine}{Indent}{Block.Trim()}{Environment.NewLine}{Environment.NewLine}</Project>{Environment.NewLine}");
                return DirectoryBuildTargetsChange.Created;
            }

            var (document, root) = Load(path);
            var block = CreateBlock(root.Name.Namespace);
            var existing = FindBlock(root);

            if (existing is not null)
            {
                if (Normalize(existing) == Normalize(block))
                {
                    return DirectoryBuildTargetsChange.Unchanged;
                }

                existing.ReplaceWith(block);
            }
            else if (root.LastNode is XText { Value: var trailing } lastText && string.IsNullOrWhiteSpace(trailing))
            {
                lastText.AddBeforeSelf(new XText($"{Environment.NewLine}{Environment.NewLine}{Indent}"), block);
            }
            else
            {
                root.Add(new XText($"{Environment.NewLine}{Environment.NewLine}{Indent}"), block, new XText(Environment.NewLine));
            }

            Save(document, path);
            return DirectoryBuildTargetsChange.Updated;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates the Breakdance block in the file's MSBuild namespace.
        /// </summary>
        /// <param name="ns">The namespace of the file's <c>Project</c> element; none in SDK-style files.</param>
        /// <returns>
        /// The <c>PropertyGroup</c> element.
        /// </returns>
        private static XElement CreateBlock(XNamespace ns)
        {
            var block = XElement.Parse(Block.Trim().ReplaceLineEndings(Environment.NewLine), LoadOptions.PreserveWhitespace);
            foreach (var element in block.DescendantsAndSelf())
            {
                element.Name = ns + element.Name.LocalName;
            }

            return block;
        }

        /// <summary>
        /// Finds the Breakdance block among the project's direct children.
        /// </summary>
        /// <param name="root">The <c>Project</c> element.</param>
        /// <returns>
        /// The block, or <see langword="null"/> when there is none.
        /// </returns>
        private static XElement FindBlock(XElement root) =>
            root.Elements(root.Name.Namespace + "PropertyGroup").FirstOrDefault(element => (string)element.Attribute("Label") == BlockLabel);

        /// <summary>
        /// Gets the <c>Directory.Build.targets</c> path in a folder after checking that the folder exists.
        /// </summary>
        /// <param name="folder">The folder to check.</param>
        /// <returns>
        /// The path of <c>Directory.Build.targets</c> in the folder.
        /// </returns>
        /// <exception cref="DirectoryNotFoundException">
        /// The folder does not exist.
        /// </exception>
        private static string GetPath(string folder)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folder);

            if (!Directory.Exists(folder))
            {
                throw new DirectoryNotFoundException($"The folder '{folder}' does not exist.");
            }

            return Path.Combine(folder, FileName);
        }

        /// <summary>
        /// Loads an existing <c>Directory.Build.targets</c>, keeping its whitespace.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        /// <returns>
        /// The document and its <c>Project</c> element.
        /// </returns>
        /// <exception cref="XmlException">
        /// The file is not well-formed XML.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The root element is not <c>Project</c>.
        /// </exception>
        private static (XDocument Document, XElement Root) Load(string path)
        {
            var document = XDocument.Load(path, LoadOptions.PreserveWhitespace);
            if (document.Root is not { Name.LocalName: "Project" } root)
            {
                throw new InvalidOperationException($"'{path}' is not an MSBuild project file: its root element is not <Project>.");
            }

            return (document, root);
        }

        /// <summary>
        /// Gets an element's XML without whitespace between nodes or line-ending differences, to compare blocks.
        /// </summary>
        /// <param name="element">The element to normalize.</param>
        /// <returns>
        /// The normalized XML.
        /// </returns>
        private static string Normalize(XElement element)
        {
            var copy = new XElement(element);
            foreach (var whitespace in copy.DescendantNodes().OfType<XText>().Where(text => string.IsNullOrWhiteSpace(text.Value)).ToList())
            {
                whitespace.Remove();
            }

            return copy.ToString(SaveOptions.DisableFormatting).ReplaceLineEndings("\n");
        }

        /// <summary>
        /// Saves the document as UTF-8 without a byte order mark, with an XML declaration only when it had one.
        /// </summary>
        /// <param name="document">The document to save.</param>
        /// <param name="path">The path of the file.</param>
        private static void Save(XDocument document, string path)
        {
            using var writer = XmlWriter.Create(path, new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                OmitXmlDeclaration = document.Declaration is null,
            });

            document.Save(writer);
        }

        #endregion

    }

}
