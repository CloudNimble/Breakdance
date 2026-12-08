namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// A class with nested types of each visibility, for the Public API report tests.
    /// </summary>
    /// <remarks>
    /// The types are nested because only a nested type can be <c>protected</c>, <c>protected internal</c>,
    /// <c>private protected</c> or <c>private</c>, and the type declaration writes those differently from a public type.
    /// </remarks>
    public class SomeOuterClass
    {

        /// <summary>
        /// A <c>protected</c> nested class.
        /// </summary>
        protected class ProtectedInner
        {
        }

        /// <summary>
        /// A <c>protected internal</c> nested class.
        /// </summary>
        protected internal class ProtectedInternalInner
        {
        }

        internal class InternalInner
        {
        }

        private protected class PrivateProtectedInner
        {
        }

        private class PrivateInner
        {
        }

    }

}
