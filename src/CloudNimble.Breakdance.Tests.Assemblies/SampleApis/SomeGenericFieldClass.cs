namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// A generic class with a static field, whose value cannot be read from the generic type definition.
    /// </summary>
    /// <typeparam name="T">The type of the field.</typeparam>
    public class SomeGenericFieldClass<T>
    {

        #region Fields

        /// <summary>
        /// A static field of the type parameter's type.
        /// </summary>
        public static T Shared;

        #endregion

    }

}
