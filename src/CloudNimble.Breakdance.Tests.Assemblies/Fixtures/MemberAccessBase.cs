namespace CloudNimble.Breakdance.Tests.Assemblies.Fixtures
{

    /// <summary>
    /// Represents a base class whose private members are not visible to reflection on a derived type.
    /// </summary>
    public class MemberAccessBase
    {

        #region Fields

        /// <summary>
        /// Represents a private field declared on the base type.
        /// </summary>
        private string _baseField = "base field";

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets a private property declared on the base type.
        /// </summary>
        private string BaseProperty { get; set; } = "base property";

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets the value of the private field declared on the base type.
        /// </summary>
        /// <returns>
        /// The field's current value.
        /// </returns>
        public string ReadBaseField()
        {
            return _baseField;
        }

        /// <summary>
        /// Gets the value of the private property declared on the base type.
        /// </summary>
        /// <returns>
        /// The property's current value.
        /// </returns>
        public string ReadBaseProperty()
        {
            return BaseProperty;
        }

        #endregion

    }

}
