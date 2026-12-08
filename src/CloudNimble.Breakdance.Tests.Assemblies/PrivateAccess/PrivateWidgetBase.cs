namespace CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess
{

    /// <summary>
    /// The base of <see cref="PrivateWidget"/>, which declares private members a derived instance cannot reach by its own type.
    /// </summary>
    public class PrivateWidgetBase
    {

        #region Fields

        private int _baseCount = 5;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the base count, which only the private field can change.
        /// </summary>
        public int BaseCount => _baseCount;

        #endregion

        #region Public Methods

        /// <summary>
        /// A generic method without parameters, which <see cref="PrivateWidget"/> hides with its own.
        /// </summary>
        /// <typeparam name="T">Any type.</typeparam>
        /// <returns>Where the method is declared, and the type argument.</returns>
        public string Make<T>() => $"base:{typeof(T).Name}";

        /// <summary>
        /// A generic method without parameters that only the base type declares.
        /// </summary>
        /// <typeparam name="T">Any type.</typeparam>
        /// <returns>The type argument.</returns>
        public string Tag<T>() => $"tag:{typeof(T).Name}";

        #endregion

        #region Private Methods

        private int BaseOnly() => _baseCount + 1;

        #endregion

    }

}
