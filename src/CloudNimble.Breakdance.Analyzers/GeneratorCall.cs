namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// One baseline generator method and the expression that calls it.
    /// </summary>
    /// <param name="Name">The display name written to the output, <c>Type.Method</c>.</param>
    /// <param name="Invocation">The C# expression that calls the method, awaited when it is asynchronous.</param>
    /// <param name="PerTfm">Whether the method runs for every target framework, or only the default one.</param>
    /// <remarks>
    /// A value type with value equality, so the incremental pipeline can tell when nothing changed.
    /// </remarks>
    internal readonly record struct GeneratorCall(string Name, string Invocation, bool PerTfm);

}
