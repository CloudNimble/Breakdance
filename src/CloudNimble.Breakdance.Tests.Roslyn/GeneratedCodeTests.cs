using System;
using System.Collections.Generic;
using CloudNimble.Breakdance.Analyzers;
using CloudNimble.Breakdance.Roslyn;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Roslyn
{

    /// <summary>
    /// Verifies <see cref="BreakdanceRoslynTestBase.VerifyGeneratedCodeIsMarked"/> and
    /// <see cref="BreakdanceRoslynTestBase.VerifyGeneratorStopsWhenCancelled"/>.
    /// </summary>
    /// <remarks>
    /// The cancellation tests measure time, so the class runs alone: under a full parallel run, a starved thread can take longer
    /// to notice its token than the check allows.
    /// </remarks>
    [TestClass]
    [DoNotParallelize]
    public class GeneratedCodeTests : BreakdanceRoslynTestBase
    {

        #region Fields

        /// <summary>
        /// How long the spinning generators keep busy: long enough that cancelling halfway leaves well over the allowance.
        /// </summary>
        private static readonly TimeSpan SpinDuration = TimeSpan.FromMilliseconds(800);

        #endregion

        #region Public Methods

        [TestMethod]
        public void VerifyGeneratedCodeIsMarked_PassesForFilesMarkedByNameAndByComment()
        {
            VerifyGeneratedCodeIsMarked(RunGenerator(new ClassNamesGenerator(), "class A { }"));
            VerifyGeneratedCodeIsMarked(RunGenerator(new BreakdanceBaselineGenerator(), "class A { }", new Dictionary<string, string>
            {
                ["IsTestingPlatformApplication"] = "true",
                ["TargetFramework"] = "net10.0",
            }));
        }

        [TestMethod]
        public void VerifyGeneratedCodeIsMarked_ReportsOnlyTheUnmarkedFile()
        {
            FluentActions.Invoking(() => VerifyGeneratedCodeIsMarked(RunGenerator(new GeneratedFileMarkingGenerator(), string.Empty)))
                .Should().Throw<InvalidOperationException>()
                .Which.Message.Should().EndWith($"- '{GeneratedFileMarkingGenerator.UnmarkedHintName}' from '{nameof(GeneratedFileMarkingGenerator)}'")
                    .And.NotContain(GeneratedFileMarkingGenerator.ByNameHintName)
                    .And.NotContain(GeneratedFileMarkingGenerator.ByCommentHintName);
        }

        [TestMethod]
        public void VerifyGeneratorStopsWhenCancelled_PassesForAFastGenerator()
        {
            VerifyGeneratorStopsWhenCancelled(new ClassNamesGenerator(), "class A { } class B { }");
        }

        [TestMethod]
        public void VerifyGeneratorStopsWhenCancelled_PassesForASlowGeneratorThatChecksItsToken()
        {
            // It stops within microseconds of the check; the allowance only absorbs a slow machine's scheduling.
            VerifyGeneratorStopsWhenCancelled(new SpinningGenerator(SpinDuration, checksCancellation: true), "class A { }", TimeSpan.FromMilliseconds(300));
        }

        [TestMethod]
        public void VerifyGeneratorStopsWhenCancelled_FailsForASlowGeneratorThatIgnoresItsToken()
        {
            FluentActions.Invoking(() => VerifyGeneratorStopsWhenCancelled(new SpinningGenerator(SpinDuration, checksCancellation: false), "class A { }"))
                .Should().Throw<InvalidOperationException>()
                // "ran to the end", or "kept running" when the driver notices the cancellation after the generator returns.
                .WithMessage("The generator 'SpinningGenerator' * ms after it was cancelled*");
        }

        #endregion

    }

}
