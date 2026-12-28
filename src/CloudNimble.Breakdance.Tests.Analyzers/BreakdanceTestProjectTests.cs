using System;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// Verifies that <see cref="BreakdanceTestProject"/> captures a child process without racing its two output streams.
    /// </summary>
    [TestClass]
    public class BreakdanceTestProjectTests
    {

        #region Public Methods

        /// <summary>
        /// A process that writes many lines to both streams returns every line.
        /// </summary>
        [TestMethod]
        public void Run_WhenStdoutAndStderrAreBothBusy_ReturnsEveryLine()
        {
            var (fileName, arguments) = OperatingSystem.IsWindows()
                ? ("cmd.exe", "/d /c \"for /L %i in (1,1,80) do @(echo out%i& echo err%i 1>&2)\"")
                : ("/bin/sh", "-c \"i=1; while [ $i -le 80 ]; do echo out$i; echo err$i >&2; i=$((i+1)); done\"");

            for (var run = 0; run < 4; run++)
            {
                using var project = new BreakdanceTestProject();
                var (exitCode, output) = project.Run(fileName, arguments);

                exitCode.Should().Be(0, output);
                output.Should().Contain("out1").And.Contain("err1").And.Contain("out80").And.Contain("err80");
            }
        }

        #endregion

    }

}
