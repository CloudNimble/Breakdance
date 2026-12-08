namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// A sealed class with a protected field, which no derived type can ever reach.
    /// </summary>
    public sealed class SomeSealedFieldClass
    {

        #region Fields

#pragma warning disable CS0628, CS0649 // A protected member in a sealed class is the case under test.
        /// <summary>
        /// A <c>protected</c> field that nothing can inherit.
        /// </summary>
        protected int ProtectedValue;
#pragma warning restore CS0628, CS0649

        #endregion

    }

}
