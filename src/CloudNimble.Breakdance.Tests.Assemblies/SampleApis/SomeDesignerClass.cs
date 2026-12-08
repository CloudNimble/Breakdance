namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// A class with the private <c>Reset</c> and <c>ShouldSerialize</c> methods a component designer looks for, for the Public
    /// API report tests.
    /// </summary>
    public class SomeDesignerClass
    {

        #region Properties

        /// <summary>
        /// Gets or sets the count, the property the designer methods belong to.
        /// </summary>
        public int Count { get; set; }

        #endregion

        #region Private Methods

        private void Reset()
        {
        }

        private void ResetCount() => Count = 0;

        private void ResetCount(int value) => Count = value;

        private void ResetMissing()
        {
        }

        private bool ShouldSerialize() => false;

        private bool ShouldSerializeCount() => Count != 0;

        private bool ShouldSerializeCount(int value) => Count != value;

        private bool ShouldSerializeMissing() => false;

        #endregion

    }

}
