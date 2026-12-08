using CloudNimble.Breakdance.Assemblies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CloudNimble.Breakdance.Extensions.MSTest2
{

    /// <summary>
    /// Provides a base for MSTest test classes that exposes the MSTest <see cref="TestContext"/>.
    /// </summary>
    /// <remarks>
    /// This API is obsolete. Use <see cref="BreakdanceTestBase"/> and the generated <c>CurrentTestContext</c> instead.
    /// Breakdance's analyzer reports a use as BREAK7001. Breakdance generates <c>CurrentTestContext</c> in every test project,
    /// typed to its test framework, so any class can reach the current test's context without this base class. The code fix
    /// derives the class from <see cref="BreakdanceTestBase"/> and replaces uses of <see cref="TestContext"/> with
    /// <c>CurrentTestContext</c>; <c>dotnet breakdance upgrade</c> applies it to a whole solution.
    /// </remarks>
    public class BreakdanceMSTestBase : BreakdanceTestBase
    {

        /// <summary>
        /// Gets or sets the context of the current test.
        /// </summary>
        /// <value>
        /// The <see cref="TestContext"/> that MSTest sets during test execution.
        /// </value>
        public TestContext TestContext { get; set; }

    }

}
