using System;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Marks the assembly that declares a type for a generated Public API baseline and verification test, in test projects that
    /// target .NET Framework.
    /// </summary>
    /// <example>
    /// <code>
    /// [TestClass]
    /// [BreakdancePublicApi(typeof(Widget))]
    /// [BreakdancePublicApi(typeof(OtherLibraryType), Filter = "OtherLibrary.Models.*")]
    /// public class PublicApiTests
    /// {
    /// }
    /// </code>
    /// Write the baselines with <c>dotnet test -p:BreakdanceGenerate=true</c>.
    /// </example>
    /// <remarks>
    /// <para>
    /// This is the form of <see cref="BreakdancePublicApiAttribute{T}"/> for .NET Framework: with a generic attribute on a test
    /// class, MSTest discovers no tests in the assembly on .NET Framework 4.8. Projects that do not target .NET Framework should
    /// use <see cref="BreakdancePublicApiAttribute{T}"/>, and Breakdance reports BREAK3101 when they use this one.
    /// </para>
    /// <para>
    /// Breakdance writes the assembly's baseline to <c>Baselines/&lt;tfm&gt;/&lt;assembly name&gt;.txt</c> when baselines are
    /// generated, and generates a test that fails when the assembly's public API no longer matches it.
    /// </para>
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class BreakdancePublicApiAttribute : Attribute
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

        /// <summary>
        /// Gets a type declared in the assembly whose public API is verified.
        /// </summary>
        /// <value>
        /// The type passed to the constructor.
        /// </value>
        public Type Type { get; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="BreakdancePublicApiAttribute"/> class for the assembly that declares the
        /// specified type.
        /// </summary>
        /// <param name="type">Any type declared in the assembly whose public API is verified.</param>
        public BreakdancePublicApiAttribute(Type type)
        {
            Type = type;
        }

        #endregion

    }

}
