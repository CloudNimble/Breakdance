namespace System.Runtime.CompilerServices
{

    /// <summary>
    /// Lets netstandard2.0 compile <c>init</c> accessors, which positional records generate.
    /// </summary>
    /// <remarks>
    /// The compiler only needs the type to exist; .NET 5 and later define it in the BCL.
    /// </remarks>
    internal static class IsExternalInit
    {
    }

}
