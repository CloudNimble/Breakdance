using System;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Marks an assembly as a Breakdance test assembly.
    /// </summary>
    /// <example>
    /// Add the attribute through MSBuild in the test project's .csproj file:
    /// <code>
    /// &lt;ItemGroup&gt;
    ///     &lt;AssemblyAttribute Include="CloudNimble.Breakdance.Assemblies.BreakdanceTestAssembly" /&gt;
    /// &lt;/ItemGroup&gt;
    /// </code>
    /// </example>
    /// <remarks>
    /// Baseline generation does not need it: the Breakdance source generator finds <see cref="BreakdanceBaselineAttribute"/>
    /// methods by their own attribute.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = false)]
    public sealed class BreakdanceTestAssemblyAttribute : Attribute
    {
    }

}
