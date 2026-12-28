namespace CloudNimble.Breakdance.Analyzers
{

    /// <summary>
    /// One baseline generator method and the details needed to call it from the registry and from a wrapper test.
    /// </summary>
    /// <param name="Name">The display name written to the output, <c>Type.Method</c>.</param>
    /// <param name="Invocation">The C# expression that calls the method from the registry, awaited when it is asynchronous.</param>
    /// <param name="PerTfm">Whether the method runs for every target framework, or only the default one.</param>
    /// <param name="ContainingNamespace">The namespace of the containing type, or empty for the global namespace.</param>
    /// <param name="ContainingTypeName">The containing type's metadata name without namespace.</param>
    /// <param name="FullyQualifiedType">The containing type as a <c>global::</c> name.</param>
    /// <param name="MethodName">The method's name.</param>
    /// <param name="QualifiedArguments">The argument list that names <c>BreakdanceGenerate.ProjectPath</c> and <c>BreakdanceBaselines.TargetFramework</c>.</param>
    /// <param name="IsStatic">Whether the method is static.</param>
    /// <param name="IsAsync">Whether the generated call must be awaited.</param>
    /// <param name="IsPartial">Whether the containing type is a top-level <c>partial</c> type.</param>
    /// <param name="IsStaticType">Whether the containing type is a static class.</param>
    /// <param name="HasTestClass">Whether the containing type already has <c>[TestClass]</c> or <c>[TestFixture]</c>.</param>
    /// <param name="TypeKeyword">The C# keyword for the containing type: <c>class</c>, <c>struct</c>, or <c>record</c>.</param>
    /// <param name="Accessibility">The C# accessibility of the containing type: <c>public</c> or <c>internal</c>.</param>
    /// <remarks>
    /// A value type with value equality, so the incremental pipeline can tell when nothing changed.
    /// </remarks>
    internal readonly record struct GeneratorCall(
        string Name,
        string Invocation,
        bool PerTfm,
        string ContainingNamespace,
        string ContainingTypeName,
        string FullyQualifiedType,
        string MethodName,
        string QualifiedArguments,
        bool IsStatic,
        bool IsAsync,
        bool IsPartial,
        bool IsStaticType,
        bool HasTestClass,
        string TypeKeyword,
        string Accessibility);

}
