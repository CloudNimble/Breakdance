namespace CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess
{

    /// <summary>
    /// The base of <see cref="OverloadSamples"/>, which declares a method the derived type hides.
    /// </summary>
    public class OverloadSamplesBase
    {

        #region Public Methods

        /// <summary>
        /// A method <see cref="OverloadSamples"/> hides with the same name and parameters.
        /// </summary>
        /// <param name="value">Any number.</param>
        public void Same(int value)
        {
        }

        #endregion

    }

}
