using CloudNimble.Breakdance.Assemblies;

namespace CloudNimble.Breakdance.Tests.Assemblies.PrivateAccess
{

    /// <summary>
    /// A type derived from <see cref="PrivateObject"/>, which <see cref="PrivateObject.Equals(object)"/> does not treat as one.
    /// </summary>
    /// <param name="obj">The object to wrap.</param>
    public class PrivateObjectSubclass(object obj) : PrivateObject(obj)
    {
    }

}
