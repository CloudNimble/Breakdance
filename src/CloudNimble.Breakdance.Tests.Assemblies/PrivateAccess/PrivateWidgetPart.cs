namespace CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess
{

    /// <summary>
    /// A part held in a private field of <see cref="PrivateWidget"/>, so a test can follow a path of members to reach it.
    /// </summary>
    public class PrivateWidgetPart
    {

        #region Fields

        private int _size = 7;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the size, which only the private field can change.
        /// </summary>
        public int Size => _size;

        private string Label => "part";

        #endregion

        #region Public Methods

        /// <summary>
        /// Doubles the size.
        /// </summary>
        public void Grow() => _size *= 2;

        #endregion

    }

}
