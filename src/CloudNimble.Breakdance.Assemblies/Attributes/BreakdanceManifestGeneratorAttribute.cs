using System;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Marks a method that generates a manifest file that is used to test functional outputs.
    /// </summary>
    /// <remarks>
    /// This API is obsolete. Use <see cref="BreakdanceBaselineAttribute"/> instead. Methods marked with this attribute still
    /// run, as if marked <c>[BreakdanceBaseline]</c> with <see cref="BreakdanceBaselineAttribute.PerTfm"/> set to
    /// <see langword="false"/>. A use is reported as BREAK7000 on every target framework, and a code fix replaces it with
    /// <c>[BreakdanceBaseline]</c>.
    /// </remarks>
    [Obsolete("Use [BreakdanceBaseline], which runs the method the same way.", DiagnosticId = "BREAK7000")]
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class BreakdanceManifestGeneratorAttribute : Attribute
    {
    }

}
