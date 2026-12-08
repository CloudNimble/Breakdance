namespace CloudNimble.Breakdance.Tests.Analyzers
{

    /// <summary>
    /// How a test project marks a referenced assembly for a Public API test.
    /// </summary>
    public enum PublicApiOptIn
    {

        /// <summary>
        /// <c>BreakdancePublicApi</c> metadata on the <c>ProjectReference</c>.
        /// </summary>
        Metadata,

        /// <summary>
        /// <c>[BreakdancePublicApi&lt;T&gt;]</c> on a class.
        /// </summary>
        GenericAttribute,

        /// <summary>
        /// <c>[BreakdancePublicApi(typeof(T))]</c> on a class.
        /// </summary>
        NonGenericAttribute,

    }

}
