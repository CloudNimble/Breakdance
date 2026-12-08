namespace CloudNimble.Breakdance.Tests.Assemblies.Fixtures
{

    /// <summary>
    /// Represents a derived class with private members of its own, in addition to those <see cref="MemberAccessBase"/> declares.
    /// </summary>
    public class MemberAccessDerived : MemberAccessBase
    {

        #region Fields

        /// <summary>
        /// Represents a private field declared on the derived type.
        /// </summary>
        private string _ownField = "own field";

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets a private property declared on the derived type.
        /// </summary>
        private string OwnProperty { get; set; } = "own property";

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets the value of the private field declared on the derived type.
        /// </summary>
        /// <returns>
        /// The field's current value.
        /// </returns>
        public string ReadOwnField()
        {
            return _ownField;
        }

        /// <summary>
        /// Gets the value of the private property declared on the derived type.
        /// </summary>
        /// <returns>
        /// The property's current value.
        /// </returns>
        public string ReadOwnProperty()
        {
            return OwnProperty;
        }

        #endregion

    }

}
