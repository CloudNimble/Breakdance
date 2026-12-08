namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// Represents one referenced assembly marked for a Public API test, with <c>BreakdancePublicApi</c> metadata on its
    /// <c>ProjectReference</c> or with a <c>BreakdancePublicApi</c> attribute.
    /// </summary>
    /// <param name="AssemblyFileName">The assembly's file name, such as <c>MyLib.dll</c>. The generated test finds it in the test output directory.</param>
    /// <param name="Filter">The <c>BreakdancePublicApi</c> value: <c>Assembly</c>, or comma-separated type name patterns.</param>
    /// <param name="IsFromAttribute">
    /// <see langword="true"/> if the assembly was marked with a <c>BreakdancePublicApi</c> attribute; <see langword="false"/> if it
    /// was marked with <c>ProjectReference</c> metadata.
    /// <see cref="BreakdancePublicApiAttributeAnalyzer"/> reports a malformed attribute filter at the attribute, so the generators
    /// skip it without reporting it again.
    /// </param>
    /// <remarks>
    /// A value type with value equality, so the incremental pipeline can tell when nothing changed.
    /// </remarks>
    internal readonly record struct PublicApiReference(string AssemblyFileName, string Filter, bool IsFromAttribute);

}
