namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// The Public API surface report of one assembly marked with <c>BreakdancePublicApi</c>, written at compile time.
    /// </summary>
    /// <param name="AssemblyFileName">The assembly's file name, such as <c>MyLib.dll</c>.</param>
    /// <param name="Report">The report, or <see langword="null"/> when the assembly is not among the project's references.</param>
    /// <remarks>
    /// A value type with value equality, so the incremental pipeline can tell when nothing changed.
    /// </remarks>
    internal readonly record struct PublicApiReport(string AssemblyFileName, string? Report);

}
