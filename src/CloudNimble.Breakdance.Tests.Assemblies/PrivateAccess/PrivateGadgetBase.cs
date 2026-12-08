namespace CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess
{

    /// <summary>
    /// The base of <see cref="PrivateGadget"/>, which declares static members the derived type inherits.
    /// </summary>
    public class PrivateGadgetBase
    {

        #region Fields

        /// <summary>
        /// A static field that a search of the derived type finds only when the hierarchy is flattened.
        /// </summary>
        protected static string _family = "gadgets";

        #endregion

        #region Public Methods

        /// <summary>
        /// A static method that a search of the derived type finds only when the hierarchy is flattened.
        /// </summary>
        /// <returns>The text <c>base</c>.</returns>
        protected static string BaseName() => "base";

        #endregion

    }

}
