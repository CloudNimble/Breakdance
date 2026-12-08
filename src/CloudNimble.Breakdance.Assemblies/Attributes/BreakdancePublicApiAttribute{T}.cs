using System;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Marks the assembly that declares <typeparamref name="T"/> for a generated Public API baseline and verification test.
    /// </summary>
    /// <typeparam name="T">Any type declared in the assembly whose public API is verified.</typeparam>
    /// <example>
    /// <code>
    /// [TestClass]
    /// [BreakdancePublicApi&lt;Widget&gt;]
    /// [BreakdancePublicApi&lt;OtherLibraryType&gt;(Filter = "OtherLibrary.Models.*")]
    /// public class PublicApiTests
    /// {
    /// }
    /// </code>
    /// Write the baselines with <c>dotnet test -p:BreakdanceGenerate=true</c>.
    /// </example>
    /// <remarks>
    /// <para>
    /// Breakdance writes the assembly's baseline to <c>Baselines/&lt;tfm&gt;/&lt;assembly name&gt;.txt</c> when baselines are
    /// generated, and generates a test that fails when the assembly's public API no longer matches it. It has the same effect
    /// as <c>BreakdancePublicApi</c> metadata on the assembly's <c>ProjectReference</c>.
    /// </para>
    /// <para>
    /// .NET Framework test projects must use <see cref="BreakdancePublicApiAttribute"/> instead: with a generic attribute on a
    /// test class, MSTest discovers no tests in the assembly on .NET Framework 4.8. Breakdance reports BREAK3100 when a project
    /// that targets .NET Framework uses this attribute.
    /// </para>
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class BreakdancePublicApiAttribute<T> : Attribute
    {

        #region Properties

        /// <summary>
        /// Gets or sets which public types the baseline covers.
        /// </summary>
        /// <value>
        /// <c>Assembly</c> for every public type, or comma-separated full type names in which <c>*</c> matches any characters,
        /// such as <c>MyLib.Models.*,MyLib.Widget</c>. The default is <c>Assembly</c>.
        /// </value>
        public string Filter { get; set; } = PublicApiBaselineHelpers.AllTypesFilter;

        #endregion

    }

}
