namespace CloudNimble.Breakdance.Tests.TUnit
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
        public static string TestName => CurrentTestContext.Metadata.TestDetails.MethodName;

        #endregion

    }

}
