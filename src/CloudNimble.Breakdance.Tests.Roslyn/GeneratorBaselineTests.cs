using System;
using System.IO;
using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="GeneratorBaselineHelpers"/>: against a baseline this project keeps, written with
    /// <c>dotnet breakdance generate</c>, and against baselines written to a temporary folder for each way a comparison can fail.
    /// </summary>
    [TestClass]
    public partial class GeneratorBaselineTests : BreakdanceRoslynTestBase
    {

        #region Fields

        /// <summary>
        /// The name this project's own generator baseline is kept under.
        /// </summary>
        private const string BaselineName = "TwoClasses";

        /// <summary>
        /// The code the baseline is generated from.
        /// </summary>
        private const string Source = "class B { } class A { }";

        private string _root = null!;

        #endregion

        #region Public Methods

        [TestInitialize]
        public void TestInitialize()
        {
            _root = Path.Combine(Path.GetTempPath(), $"bd_{Guid.NewGuid():N}");
        }

        [TestCleanup]
        public void TestCleanup()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        /// <summary>
        /// Writes this project's generator baseline, when run by <c>dotnet breakdance generate</c>.
        /// </summary>
        /// <param name="projectPath">The test project directory.</param>
        [BreakdanceBaseline]
        public void WriteClassNamesBaseline(string projectPath)
        {
            GeneratorBaselineHelpers.WriteBaseline(projectPath, BaselineName, RunGenerator(new ClassNamesGenerator(), Source));
        }

        [TestMethod]
        public void VerifyBaseline_MatchesTheBaselineThisProjectKeeps()
        {
            GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new ClassNamesGenerator(), Source));
        }

        [TestMethod]
        public void WriteBaseline_WritesOneTextFilePerGeneratedFile_InTheGeneratorsFolder()
        {
            var folder = GeneratorBaselineHelpers.WriteBaseline(_root, BaselineName, RunGenerator(new ClassNamesGenerator(), Source));

            folder.Should().Be(Path.Combine(_root, PublicApiBaselineHelpers.BaselinesFolderName, GeneratorBaselineHelpers.GeneratorsFolderName, BaselineName));
            File.ReadAllText(Path.Combine(folder, nameof(ClassNamesGenerator), "Names.g.cs.txt")).Should().Be("// A,B");
        }

        [TestMethod]
        public void VerifyBaseline_PassesForTheSameOutput()
        {
            GeneratorBaselineHelpers.WriteBaseline(_root, BaselineName, RunGenerator(new ClassNamesGenerator(), Source));

            GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new ClassNamesGenerator(), Source), rootPath: _root);
        }

        [TestMethod]
        public void VerifyBaseline_ReportsTheFirstChangedLine()
        {
            GeneratorBaselineHelpers.WriteBaseline(_root, BaselineName, RunGenerator(new ClassNamesGenerator(), Source));

            FluentActions.Invoking(() => GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new ClassNamesGenerator(), Source + " class C { }"), rootPath: _root))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*- ClassNamesGenerator/Names.g.cs.txt: line 1 was '// A,B', now '// A,B,C'*run 'dotnet breakdance generate' and review the baseline diff.");
        }

        [TestMethod]
        public void VerifyBaseline_ReportsFilesNoLongerGenerated_AndFilesNotInTheBaseline()
        {
            var folder = GeneratorBaselineHelpers.WriteBaseline(_root, BaselineName, RunGenerator(new GeneratedFileMarkingGenerator(), string.Empty));
            File.Delete(Path.Combine(folder, nameof(GeneratedFileMarkingGenerator), GeneratedFileMarkingGenerator.ByNameHintName + ".txt"));
            File.WriteAllText(Path.Combine(folder, nameof(GeneratedFileMarkingGenerator), "Removed.g.cs.txt"), "// gone");

            FluentActions.Invoking(() => GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new GeneratedFileMarkingGenerator(), string.Empty), rootPath: _root))
                .Should().Throw<InvalidOperationException>()
                .Which.Message.Should().Contain($"- GeneratedFileMarkingGenerator/{GeneratedFileMarkingGenerator.ByNameHintName}.txt: generated, but not in the baseline")
                    .And.Contain("- GeneratedFileMarkingGenerator/Removed.g.cs.txt: in the baseline, but no longer generated");
        }

        [TestMethod]
        public void WriteBaseline_RemovesFilesTheGeneratorNoLongerWrites()
        {
            var folder = GeneratorBaselineHelpers.WriteBaseline(_root, BaselineName, RunGenerator(new ClassNamesGenerator(), Source));
            var stale = Path.Combine(folder, nameof(ClassNamesGenerator), "Stale.g.cs.txt");
            File.WriteAllText(stale, "// stale");

            GeneratorBaselineHelpers.WriteBaseline(_root, BaselineName, RunGenerator(new ClassNamesGenerator(), Source));

            File.Exists(stale).Should().BeFalse();
            GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new ClassNamesGenerator(), Source), rootPath: _root);
        }

        [TestMethod]
        public void VerifyBaseline_WithoutABaseline_SaysHowToWriteOne()
        {
            FluentActions.Invoking(() => GeneratorBaselineHelpers.VerifyBaseline("Missing", RunGenerator(new ClassNamesGenerator(), Source), rootPath: _root))
                .Should().Throw<DirectoryNotFoundException>()
                .WithMessage("No generator baseline is kept under 'Missing' at '*'. Generate it with 'dotnet breakdance generate'.");
        }

        [TestMethod]
        public void VerifyBaseline_ForOneGenerator_ComparesOnlyItsFolder()
        {
            GeneratorBaselineHelpers.WriteBaseline(_root, BaselineName, RunGenerator(new ClassNamesGenerator(), Source));
            GeneratorBaselineHelpers.WriteBaseline(_root, BaselineName, RunGenerator(new GeneratedFileMarkingGenerator(), string.Empty));

            // The folder now holds two generators; comparing one generator's run ignores the other's folder.
            GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new ClassNamesGenerator(), Source), typeof(ClassNamesGenerator), _root);
            FluentActions.Invoking(() => GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new ClassNamesGenerator(), Source), rootPath: _root))
                .Should().Throw<InvalidOperationException>("without the filter, the other generator's files are expected too");
            FluentActions.Invoking(() => GeneratorBaselineHelpers.VerifyBaseline(BaselineName, RunGenerator(new ClassNamesGenerator(), Source), typeof(ThrowingGenerator), _root))
                .Should().Throw<ArgumentException>().WithMessage("The generator 'ThrowingGenerator' is not part of this run.*");
        }

        #endregion

    }

}
