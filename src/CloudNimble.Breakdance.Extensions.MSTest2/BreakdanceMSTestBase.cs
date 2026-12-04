using CloudNimble.Breakdance.Assemblies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Extensions.MSTest2
{

    /// <summary>
    /// A base class for testing that provides an MSTest <see cref="TestContext" />.
    /// </summary>
    /// <remarks>
    /// Obsolete (BREAK7001, reported by Breakdance's analyzer): Breakdance generates <c>CurrentTestContext</c> in every test
    /// project, typed to its test framework, so any class can reach the current test's context without this base class. The
    /// code fix derives the class from <see cref="BreakdanceTestBase"/> and replaces uses of <see cref="TestContext"/> with
    /// <c>CurrentTestContext</c>; <c>dotnet breakdance upgrade</c> applies it to a whole solution.
    /// </remarks>
    public class BreakdanceMSTestBase : BreakdanceTestBase
    {

        /// <summary>
        /// The <see cref="TestContext" /> populated by MSTest during test execution.
        /// </summary>
        public TestContext TestContext { get; set; }

    }

}
