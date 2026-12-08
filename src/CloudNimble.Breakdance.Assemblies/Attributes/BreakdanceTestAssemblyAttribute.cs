using System;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Marked an assembly as a Breakdance test assembly. Breakdance no longer reads it, and using it fails the build.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This API is obsolete. Remove the attribute; nothing replaces it. Before 10.0, <c>dotnet breakdance generate</c> ran
    /// baseline generators only in assemblies that carried it. The Breakdance source generator now finds
    /// <see cref="BreakdanceBaselineAttribute"/> methods by their own attribute, so the marker does nothing.
    /// </para>
    /// <para>
    /// A use is error BREAK7002. Its code fix removes the attribute from a C# file such as <c>AssemblyInfo.cs</c>, and the
    /// <c>&lt;AssemblyAttribute&gt;</c> item from the project file, where earlier releases told you to add it.
    /// <c>dotnet breakdance upgrade</c> removes the project file item from every project in a solution.
    /// </para>
    /// </remarks>
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = false)]
    [Obsolete("Breakdance no longer reads this attribute. Remove it; when the project file adds it, remove the AssemblyAttribute item.", true, DiagnosticId = "BREAK7002")]
    public sealed class BreakdanceTestAssemblyAttribute : Attribute
    {
    }

}
