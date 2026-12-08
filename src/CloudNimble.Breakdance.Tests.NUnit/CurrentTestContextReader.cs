namespace CloudNimble.Breakdance.Tests.NUnit
{

    /// <summary>
    /// Reads the current test's name from a class that derives from nothing, the way a test helper does.
    /// </summary>
    public static class CurrentTestContextReader
    {

        #region Properties

        /// <summary>
        /// Gets the name of the test method that is running.
        /// </summary>
        public static string TestName => CurrentTestContext.Test.MethodName;

        #endregion

    }

}
